// MP27: Knowledge Assistant workspace. It retrieves authorized, evidence-backed
// excerpts from the existing document-intelligence corpus and controlled
// document registry. The UI never presents search relevance as authority and
// never invents a generative answer: the backend labels each result and the
// original source remains one click away.

import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import {
  ArrowRight, BadgeCheck, FileText, Search, SendHorizontal, ShieldCheck,
  ShieldQuestion, ShieldX, Sparkles,
} from 'lucide-react';
import { api } from '../api/client';
import { formatCount, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Empty, Field, Page, Pill, Section, Select, Skeleton, TextArea, TextInput,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import { AiFailureNotice } from '../components/AiFailureNotice';
import { useApi } from '../components/useApi';

interface SearchHit {
  sourceKind: string;
  sourceId: string;
  title: string;
  manufacturerName?: string | null;
  productName?: string | null;
  documentNumber?: string | null;
  declaredRevision?: string | null;
  processingState?: string | null;
  verificationState: string;
  verified: boolean;
  superseded: boolean;
  sectionTitle?: string | null;
  pageNumber?: number | null;
  matchKind?: string | null;
  excerpt?: string | null;
  citationId: string;
  route: string;
  sourceDate?: string | null;
  warnings: string[];
}

interface SearchResponse {
  hits: SearchHit[];
  total: number;
  method: string;
  limitations: string[];
}

interface Evidence {
  citationId: string;
  sourceKind: string;
  sourceId: string;
  title: string;
  manufacturerName?: string | null;
  productName?: string | null;
  documentNumber?: string | null;
  declaredRevision?: string | null;
  processingState?: string | null;
  verificationState: string;
  verified: boolean;
  superseded: boolean;
  sectionTitle?: string | null;
  pageNumber?: number | null;
  chunkKind?: string | null;
  excerpt: string;
  route: string;
  sourceDate?: string | null;
  warnings: string[];
}

interface Conflict {
  kind: string;
  explanation: string;
  citationIds: string[];
}

interface RelatedSource {
  sourceKind: string;
  sourceId: string;
  title: string;
  relation: string;
  declaredRevision?: string | null;
  verified: boolean;
  superseded: boolean;
  route: string;
}

interface Answer {
  status: string;
  query: string;
  evidence: Evidence[];
  conflicts: Conflict[];
  related: RelatedSource[];
  limitations: string[];
  method: string;
  generative: boolean;
  evidenceCap: number;
  generatedAtUtc: string;
}

interface CitationResolution {
  citationId: string;
  available: boolean;
  unavailableReason?: string | null;
  evidence?: Evidence | null;
}

interface CompareLine { side: string; text: string; pageNumber?: number | null; sectionTitle?: string | null }
interface FieldDiff { field: string; left?: string | null; right?: string | null }
interface CompareResult {
  supported: boolean;
  method: string;
  limitation?: string | null;
  leftDocumentId: string;
  rightDocumentId: string;
  added: CompareLine[];
  removed: CompareLine[];
  unchanged: CompareLine[];
  leftPageCount: number;
  rightPageCount: number;
  fieldDiffs: FieldDiff[];
  persisted: boolean;
}

interface ManufacturerOption { manufacturerId: string; name: string }
interface ProductOption { productId: string; name: string; productCode?: string | null }

const LIMITATIONS: Record<string, string> = {
  'keyword-search-only': 'kaLimKeyword',
  'no-semantic-search': 'kaLimSemantic',
  'no-generative-model': 'kaLimNoGenerative',
  'no-claim-entailment': 'kaLimNoEntailment',
  'snippets-require-download-permission': 'kaLimSnippets',
  'no-page-metadata': 'kaLimNoPage',
  'partial-extraction': 'kaLimPartial',
  'unverified-source': 'kaLimUnverified',
  'superseded-source': 'kaLimSuperseded',
  'controlled-documents-ignore-manufacturer-filter': 'kaLimTechFilter',
  'result-cap-applied': 'kaLimResultCap',
  'historical-source-not-current-guidance': 'kaLimHistorical',
  'document-sources-require-assets-read': 'kaLimDocumentAccess',
  'no-document-content-matched': 'kaLimNoDocMatch',
  'source-search-failed': 'kaLimSearchFailed',
};

const STATUS: Record<string, { label: string; hint: string; tone: 'ok' | 'warn' | 'mute' | 'info' }> = {
  grounded: { label: 'kaStatusGrounded', hint: 'kaStatusGroundedHint', tone: 'ok' },
  partial: { label: 'kaStatusPartial', hint: 'kaStatusPartialHint', tone: 'warn' },
  'unverified-only': { label: 'kaStatusUnverified', hint: 'kaStatusUnverifiedHint', tone: 'warn' },
  insufficient: { label: 'kaStatusInsufficient', hint: 'kaStatusInsufficientHint', tone: 'mute' },
  'content-permission-required': { label: 'kaStatusPermission', hint: 'kaStatusPermissionHint', tone: 'info' },
};

const CATEGORY_KEYS: Record<string, string> = {
  Helpful: 'kaCatHelpful',
  NotHelpful: 'kaCatNotHelpful',
  MissingSource: 'kaCatMissingSource',
  OutdatedSource: 'kaCatOutdatedSource',
  IncorrectCitation: 'kaCatIncorrectCitation',
  PossibleConflict: 'kaCatPossibleConflict',
  MisleadingSummary: 'kaCatMisleadingSummary',
};

function tr(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function limitationLabel(t: Dict, code: string): string {
  return tr(t, LIMITATIONS[code] ?? code);
}

function sourceKindLabel(t: Dict, kind: string): string {
  return kind === 'controlled-document' ? t.kaControlledDocuments : t.kaDocuments;
}

// Meta questions ("what can you do?") are answered from localized capability
// copy. They must never hit the document lookup: an empty evidence response is
// a 404 by contract, which would log console errors and show a no-grounded
// state to a question that isn't about documents at all.
const META_PHRASES = [
  'what can you do', 'what can you answer', 'how can you help',
  'چه کارهایی می‌توانی انجام دهی', 'چه کاری می‌توانی انجام دهی', 'چه کار می‌توانی',
  'چطور می‌توانی کمک', 'ماذا يمكنك أن تفعل', 'كيف يمكنك المساعدة',
  'was kannst du tun', 'wie kannst du helfen',
];

function isMetaQuestion(query: string): boolean {
  const q = query.trim().toLowerCase().replace(/\u200c/g, '');
  if (q === 'help' || q === 'کمک' || q === 'مساعدة' || q === 'hilfe') return true;
  return META_PHRASES.some((p) => q.includes(p.replace(/\u200c/g, '')));
}

function conflictLabel(t: Dict, kind: string): string {
  if (kind === 'declared-revision-difference') return t.kaConflictRevision;
  if (kind === 'same-revision-different-content') return t.kaConflictSameRevision;
  if (kind === 'mixed-verification') return t.kaConflictMixed;
  return kind;
}

function relatedLabel(t: Dict, relation: string): string {
  return relation === 'same-product' ? t.kaRelatedSameProduct
    : relation === 'same-manufacturer' ? t.kaRelatedSameManufacturer : relation;
}

/* ---------------- chat surface primitives (page-local) ---------------- */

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

function StatusPill({ verified, superseded, t }: { verified: boolean; superseded: boolean; t: Dict }) {
  if (superseded) return <Chip tone="warn" icon={ShieldX}>{t.kaSuperseded}</Chip>;
  return verified
    ? <Chip tone="ok" icon={ShieldCheck}>{t.kaVerified}</Chip>
    : <Chip tone="mute" icon={ShieldQuestion}>{t.kaUnverified}</Chip>;
}

/** Source identity chips shared by result cards and evidence cards. */
function SourceChips({ hit, t, lang }: {
  hit: Pick<SearchHit, 'sourceKind' | 'declaredRevision' | 'pageNumber' | 'processingState'>;
  t: Dict;
  lang: 'fa' | 'en' | 'ar' | 'de' | 'ru';
}) {
  return (
    <span className="flex flex-wrap items-center gap-1">
      <Chip
        tone={hit.sourceKind === 'controlled-document' ? 'accent' : 'mute'}
        icon={hit.sourceKind === 'controlled-document' ? ShieldCheck : FileText}
      >
        {sourceKindLabel(t, hit.sourceKind)}
      </Chip>
      {hit.declaredRevision ? <Chip tone="mute">{t.kaRevision}: {hit.declaredRevision}</Chip> : null}
      {hit.pageNumber ? <Chip tone="mute">{t.kaPage}: {formatCount(hit.pageNumber, lang)}</Chip> : null}
      {hit.processingState ? <Chip tone="warn">{hit.processingState}</Chip> : null}
    </span>
  );
}

function EvidenceCard({
  evidence, t, lang, onCitation, resolving,
}: {
  evidence: Evidence;
  t: Dict;
  lang: 'fa' | 'en' | 'ar' | 'de' | 'ru';
  onCitation: (id: string) => void;
  resolving: string | null;
}) {
  return (
    <article className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
      <div className="p-3">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div className="min-w-0 flex-1">
            <SourceChips hit={evidence} t={t} lang={lang} />
            <p dir="auto" className="mt-1.5 text-sm font-semibold leading-6">{evidence.title}</p>
            <p className="mt-0.5 truncate text-xs st-mute">
              {[evidence.manufacturerName, evidence.productName, evidence.documentNumber].filter(Boolean).join(' · ')}
            </p>
          </div>
          <StatusPill verified={evidence.verified} superseded={evidence.superseded} t={t} />
        </div>
        <div className="mt-2 flex flex-wrap gap-x-3 gap-y-1 text-xs st-faint">
          {evidence.sectionTitle ? <span dir="auto">{t.kaSection}: {evidence.sectionTitle}</span> : null}
          {evidence.sourceDate ? <span>{formatDateTime(evidence.sourceDate, lang)}</span> : null}
        </div>
        {evidence.excerpt ? (
          <blockquote
            dir="auto"
            className="relative mt-2.5 rounded-[var(--r-sm)] border-s-[3px] border-[var(--accent)] bg-[var(--surface-tint)] px-3 py-2 text-[0.875rem] leading-6"
          >
            {evidence.excerpt}
          </blockquote>
        ) : (
          <p className="mt-2 text-xs st-faint">{t.kaExcerptUnavailable}</p>
        )}
        {evidence.warnings.length > 0 ? (
          <ul className="mt-2 flex flex-col gap-0.5 text-xs st-mute">
            {evidence.warnings.map((w) => <li key={w}>· {limitationLabel(t, w)}</li>)}
          </ul>
        ) : null}
      </div>
      <div className="flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
        <Link
          to={evidence.route}
          className="inline-flex min-h-[36px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent-soft)] dark:text-[var(--accent)]"
        >
          {t.kaOpenSource}
          <ArrowRight aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
        </Link>
        <Button
          type="button"
          size="sm"
          variant="ghost"
          disabled={resolving === evidence.citationId}
          onClick={() => onCitation(evidence.citationId)}
        >
          {resolving === evidence.citationId ? t.kaResolving : t.kaCitation}
        </Button>
        <span dir="ltr" className="tnum ms-auto max-w-full truncate text-[0.625rem] st-faint">{evidence.citationId}</span>
      </div>
    </article>
  );
}

function LimitationList({ codes, t }: { codes: string[]; t: Dict }) {
  if (codes.length === 0) return null;
  return (
    <ul className="mt-2 flex flex-col gap-0.5 text-xs st-mute">
      {codes.map((code) => <li key={code}>· {limitationLabel(t, code)}</li>)}
    </ul>
  );
}

export function KnowledgeAssistantPage() {
  const { orgId } = useParams();
  const { t, lang } = useLang();
  const [query, setQuery] = useState('');
  const [sourceKind, setSourceKind] = useState('all');
  const [verifiedOnly, setVerifiedOnly] = useState(false);
  const [manufacturerId, setManufacturerId] = useState('');
  const [productId, setProductId] = useState('');
  const [search, setSearch] = useState<SearchResponse | null>(null);
  const [answer, setAnswer] = useState<Answer | null>(null);
  const [meta, setMeta] = useState(false);
  const [busy, setBusy] = useState<'search' | 'ask' | null>(null);
  const [lastMode, setLastMode] = useState<'search' | 'ask'>('ask');
  const [error, setError] = useState<unknown>(null);
  const [citation, setCitation] = useState<CitationResolution | null>(null);
  const [resolving, setResolving] = useState<string | null>(null);
  const [feedbackCategory, setFeedbackCategory] = useState('Helpful');
  const [feedbackComment, setFeedbackComment] = useState('');
  const [feedbackBusy, setFeedbackBusy] = useState(false);
  const [feedbackSaved, setFeedbackSaved] = useState(false);
  const [leftDoc, setLeftDoc] = useState('');
  const [rightDoc, setRightDoc] = useState('');
  const [compare, setCompare] = useState<CompareResult | null>(null);
  const [compareBusy, setCompareBusy] = useState(false);

  const makers = useApi<ManufacturerOption[]>(`/orgs/${orgId}/knowledge/manufacturers`);
  const products = useApi<ProductOption[]>(`/orgs/${orgId}/knowledge/products`);
  const canSubmit = query.trim().length >= 2 && !busy;

  async function run(mode: 'search' | 'ask') {
    // Capability/meta questions are answered locally, before any lookup.
    if (isMetaQuestion(query)) {
      setLastMode(mode);
      setSearch(null);
      setAnswer(null);
      setError(null);
      setMeta(true);
      setFeedbackSaved(false);
      setCitation(null);
      return;
    }
    setMeta(false);
    setBusy(mode);
    setLastMode(mode);
    setError(null);
    setFeedbackSaved(false);
    setCitation(null);
    try {
      const body = {
        query: query.trim(),
        sourceKind,
        verifiedOnly,
        manufacturerId: manufacturerId || null,
        productId: productId || null,
      };
      if (mode === 'search') {
        setSearch(await api<SearchResponse>(`/orgs/${orgId}/knowledge-assistant/search`, {
          method: 'POST', body: JSON.stringify(body),
        }));
        setAnswer(null);
      } else {
        // Preserve retrieved sources when Ask returns a typed no-grounded,
        // provider, budget or rate-limit problem. Parallel Promise.all used to
        // discard the successful search result and leave only a bare error.
        setAnswer(null);
        const nextSearch = await api<SearchResponse>(`/orgs/${orgId}/knowledge-assistant/search`, {
          method: 'POST', body: JSON.stringify(body),
        });
        setSearch(nextSearch);
        const nextAnswer = await api<Answer>(`/orgs/${orgId}/knowledge-assistant/ask`, {
          method: 'POST', body: JSON.stringify(body),
        });
        setAnswer(nextAnswer);
      }
    } catch (cause) {
      setError(cause);
    } finally {
      setBusy(null);
    }
  }

  function clear() {
    setQuery('');
    setSearch(null);
    setAnswer(null);
    setMeta(false);
    setError(null);
    setCitation(null);
    setCompare(null);
    setFeedbackSaved(false);
    setFeedbackComment('');
  }

  async function resolveCitation(citationId: string) {
    setResolving(citationId);
    setCitation(null);
    try {
      setCitation(await api<CitationResolution>(
        `/orgs/${orgId}/knowledge-assistant/citations/${encodeURIComponent(citationId)}`));
    } catch {
      setCitation({ citationId, available: false, unavailableReason: 'source-access-denied' });
    } finally {
      setResolving(null);
    }
  }

  async function submitFeedback() {
    if (!answer) return;
    setFeedbackBusy(true);
    setFeedbackSaved(false);
    try {
      await api(`/orgs/${orgId}/knowledge-assistant/feedback`, {
        method: 'POST',
        body: JSON.stringify({
          query: answer.query,
          answerStatus: answer.status,
          category: feedbackCategory,
          comment: feedbackComment || null,
          citationIds: answer.evidence.map((e) => e.citationId),
        }),
      });
      setFeedbackSaved(true);
      setFeedbackComment('');
    } catch (cause) {
      setError(cause);
    } finally {
      setFeedbackBusy(false);
    }
  }

  async function runCompare() {
    setCompareBusy(true);
    setCompare(null);
    try {
      setCompare(await api<CompareResult>(`/orgs/${orgId}/knowledge-assistant/compare`, {
        method: 'POST',
        body: JSON.stringify({ leftDocumentId: leftDoc, rightDocumentId: rightDoc }),
      }));
    } catch (cause) {
      setError(cause);
    } finally {
      setCompareBusy(false);
    }
  }

  const documentHits = [...new Map(
    [...(search?.hits ?? []), ...(answer?.evidence ?? [])]
      .filter((x) => x.sourceKind === 'document')
      .map((x) => [x.sourceId, x])).values()];

  const status = answer ? STATUS[answer.status] : null;
  const makersList = makers.data ?? [];
  const productsList = products.data ?? [];

  return (
    <Page
      title={t.kaTitle}
      eyebrow={t.kaEyebrow}
      description={t.kaDescription}
    >
      <div className="mb-4 flex items-start gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-xs st-mute">
        <ShieldCheck aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--ok)]" />
        <p className="min-w-0">
          <strong className="text-[var(--ink)]">{t.kaReadOnly}</strong> {t.kaDeterministic}
        </p>
      </div>

      {/* Composer: one obvious send affordance, icon-led field, quiet alternates. */}
      <section className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-2)] sm:p-4">
        <label htmlFor="ka-composer" className="mb-1.5 block text-[0.8125rem] font-semibold">
          {t.kaQuestion}
        </label>
        <div className="relative">
          <Search aria-hidden className="pointer-events-none absolute start-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[var(--ink-3)]" />
          <TextInput
            id="ka-composer"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder={t.kaQuestionPh}
            maxLength={500}
            aria-label={t.kaQuestion}
            className="min-h-[52px] ps-10 text-[0.9375rem]"
            style={{ paddingInlineStart: '2.5rem' }}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && canSubmit) { e.preventDefault(); void run('ask'); }
            }}
          />
        </div>
        <div className="mt-2 flex flex-wrap items-center gap-2">
          <Button type="button" disabled={!canSubmit} onClick={() => void run('ask')} className="gap-2">
            <SendHorizontal aria-hidden className="h-4 w-4 rtl:rotate-180" />
            {busy === 'ask' ? t.kaSearching : t.kaAsk}
          </Button>
          <Button type="button" variant="secondary" disabled={!canSubmit} onClick={() => void run('search')} className="gap-2">
            <Search aria-hidden className="h-4 w-4" />
            {busy === 'search' ? t.kaSearching : t.kaSearch}
          </Button>
          <Button type="button" variant="ghost" onClick={clear}>{t.kaClear}</Button>
        </div>
      </section>

      <Section title={t.kaFilters} hint={t.kaFilterNote}>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label={t.kaSourceKind}>
            <Select value={sourceKind} onChange={(e) => setSourceKind(e.target.value)}>
              <option value="all">{t.kaAllSources}</option>
              <option value="document">{t.kaDocuments}</option>
              <option value="controlled-document">{t.kaControlledDocuments}</option>
            </Select>
          </Field>
          <Field label={t.kaManufacturer}>
            <Select value={manufacturerId} onChange={(e) => setManufacturerId(e.target.value)}>
              <option value="">{t.kaAll}</option>
              {makersList.map((m) => <option key={m.manufacturerId} value={m.manufacturerId}>{m.name}</option>)}
            </Select>
          </Field>
          <Field label={t.kaProduct}>
            <Select value={productId} onChange={(e) => setProductId(e.target.value)}>
              <option value="">{t.kaAll}</option>
              {productsList.map((p) => (
                <option key={p.productId} value={p.productId}>
                  {p.productCode ? `${p.productCode} · ${p.name}` : p.name}
                </option>
              ))}
            </Select>
          </Field>
          <label className="flex min-h-[44px] items-center gap-2 self-end rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 text-sm">
            <input
              type="checkbox"
              checked={verifiedOnly}
              onChange={(e) => setVerifiedOnly(e.target.checked)}
              className="h-4 w-4 accent-[var(--accent)]"
            />
            {t.kaVerifiedOnly}
          </label>
        </div>
      </Section>

      {error ? <div className="my-4"><AiFailureNotice error={error} onRetry={() => void run(lastMode)} /></div> : null}

      <div className="mt-4 grid gap-4 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.3fr)]">
        <Section title={t.kaResults}
          hint={search ? t.kaResultsCount.replace('{0}', formatCount(search.total, lang)) : undefined}>
          {!search ? (busy ? <Skeleton lines={3} /> : <Empty>{t.kaSearchAhead}</Empty>) : search.hits.length === 0 ? (
            <Empty>{t.kaNoResults}</Empty>
          ) : (
            <ul tabIndex={0} aria-label={t.kaResults} className="flex max-h-[760px] flex-col gap-2 overflow-y-auto pe-1">
              {search.hits.map((hit) => (
                <li key={hit.citationId} className="group rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0 flex-1">
                      <SourceChips hit={hit} t={t} lang={lang} />
                      <p dir="auto" className="mt-1.5 text-sm font-semibold leading-6">{hit.title}</p>
                      <p className="mt-0.5 truncate text-xs st-mute">
                        {[hit.manufacturerName, hit.productName].filter(Boolean).join(' · ')}
                      </p>
                    </div>
                    <StatusPill verified={hit.verified} superseded={hit.superseded} t={t} />
                  </div>
                  {hit.sectionTitle ? <p dir="auto" className="mt-1 truncate text-xs st-faint">{hit.sectionTitle}</p> : null}
                  {hit.excerpt ? (
                    <p dir="auto" className="mt-1.5 line-clamp-3 border-s-2 border-[var(--border-strong)] ps-2 text-xs leading-6">
                      {hit.excerpt}
                    </p>
                  ) : null}
                  <div className="mt-1.5 flex flex-wrap items-center gap-1">
                    <Link
                      to={hit.route}
                      className="inline-flex min-h-[36px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent-soft)] dark:text-[var(--accent)]"
                    >
                      {t.kaOpenSource}
                      <ArrowRight aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
                    </Link>
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="text-xs"
                      disabled={resolving === hit.citationId}
                      onClick={() => void resolveCitation(hit.citationId)}
                    >
                      {t.kaCitation}
                    </Button>
                  </div>
                </li>
              ))}
            </ul>
          )}
          {search ? <LimitationList codes={search.limitations} t={t} /> : null}
        </Section>

        <div className="flex min-w-0 flex-col gap-4">
          {!answer ? (
            <Section title={t.kaAnswer} hint={t.kaAnswerHint}>
              {meta ? (
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                  <p className="text-sm font-bold">{t.kaMetaTitle}</p>
                  <p className="mt-1 text-sm leading-6 st-mute">{t.kaMetaBody}</p>
                </div>
              ) : busy === 'ask' ? <Skeleton lines={4} /> : error ? (
                <Empty title={t.aiNoGroundedTitle}>{t.aiNoGroundedBody}</Empty>
              ) : <Empty>{t.kaSearchAhead}</Empty>}
            </Section>
          ) : (
            <>
              {/* Conversational thread: the question, then the evidence-labelled reply. */}
              <div className="flex flex-col gap-2">
                <div className="flex justify-end">
                  <p dir="auto" className="max-w-[92%] rounded-[var(--r-lg)] rounded-ee-[var(--r-sm)] bg-[var(--accent-soft)] px-3.5 py-2.5 text-sm leading-6 text-[var(--ink)]">
                    {answer.query}
                  </p>
                </div>
                <div className="flex items-start gap-2">
                  <span aria-hidden className="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-[var(--surface-tint)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    <Sparkles className="h-4 w-4" />
                  </span>
                  <div className="min-w-0 flex-1 rounded-[var(--r-lg)] rounded-es-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                    <div className="flex flex-wrap items-center gap-2">
                      <Pill tone={status?.tone ?? 'mute'}>
                        {tr(t, status?.label ?? 'kaStatusInsufficient')}
                      </Pill>
                      <span className="text-xs st-mute">
                        {t.kaEvidence}: {formatCount(answer.evidence.length, lang)}
                      </span>
                      <span className="text-xs st-faint">· {t.kaMethod}: {answer.method} · {t.kaNoGenerative}</span>
                    </div>
                    <p className="mt-2 text-sm leading-6">{tr(t, status?.hint ?? 'kaStatusInsufficientHint')}</p>
                    <p className="mt-1.5 text-xs st-faint">
                      {answer.generatedAtUtc ? formatDateTime(answer.generatedAtUtc, lang) : ''}
                    </p>
                  </div>
                </div>
              </div>

              <Section title={t.kaEvidence} hint={t.kaEvidenceHint}>
                {answer.evidence.length === 0 ? <Empty title={t.aiNoGroundedTitle}>{t.aiNoGroundedBody}</Empty> : (
                  <div className="flex flex-col gap-2">
                    {answer.evidence.map((e) => (
                      <EvidenceCard key={e.citationId} evidence={e} t={t} lang={lang}
                        onCitation={(id) => void resolveCitation(id)} resolving={resolving} />
                    ))}
                  </div>
                )}
                {citation ? (
                  <div data-testid="ka-citation-resolution"
                    className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                    {!citation.available ? (
                      <p className="flex items-center gap-2">
                        <ShieldX aria-hidden className="h-4 w-4 shrink-0 text-[var(--err)]" />
                        {t.kaCitationDenied}
                      </p>
                    ) : (
                      <>
                        <div className="flex flex-wrap items-center gap-1.5">
                          <Chip tone="accent" icon={BadgeCheck}>{t.kaCitation}</Chip>
                          <span dir="ltr" className="tnum truncate text-xs st-mute">{citation.citationId}</span>
                        </div>
                        <p className="mt-2 font-semibold">{citation.evidence?.title}</p>
                        {citation.evidence?.excerpt ? (
                          <blockquote dir="auto" className="mt-2 rounded-[var(--r-sm)] border-s-[3px] border-[var(--accent)] bg-[var(--surface)] px-3 py-2 leading-6">
                            {citation.evidence.excerpt}
                          </blockquote>
                        ) : <p className="mt-1 text-xs st-faint">{t.kaExcerptUnavailable}</p>}
                        {citation.evidence?.route ? (
                          <Link className="mt-2 inline-flex min-h-[36px] items-center gap-1 text-sm font-semibold text-[var(--accent-ink)] hover:underline dark:text-[var(--accent)]"
                            to={citation.evidence.route}>
                            {t.kaOpenSource}
                            <ArrowRight aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
                          </Link>
                        ) : null}
                      </>
                    )}
                  </div>
                ) : null}
                <LimitationList codes={answer.limitations} t={t} />
              </Section>

              <Section title={t.kaConflicts} hint={t.kaConflictsHint}>
                {answer.conflicts.length === 0 ? <p className="text-sm st-mute">{t.kaNoConflicts}</p> : (
                  <ul className="flex flex-col gap-2">
                    {answer.conflicts.map((c, i) => (
                      <li key={`${c.kind}-${i}`} className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2.5 text-sm">
                        <p className="font-semibold">{conflictLabel(t, c.kind)}</p>
                        <p className="mt-1 break-all text-xs st-faint">{c.citationIds.join(' · ')}</p>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>

              <Section title={t.kaRelated} hint={t.kaRelatedHint}>
                {answer.related.length === 0 ? <p className="text-sm st-mute">{t.kaNoRelated}</p> : (
                  <ul className="flex flex-col gap-1.5">
                    {answer.related.map((r) => (
                      <li key={r.sourceId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] px-2.5 py-2">
                        <div className="min-w-0">
                          <p className="truncate text-sm font-semibold">{r.title}</p>
                          <p className="mt-0.5 flex flex-wrap items-center gap-1">
                            <Chip tone="mute">{relatedLabel(t, r.relation)}</Chip>
                            {r.declaredRevision ? <Chip tone="mute">{t.kaRevision}: {r.declaredRevision}</Chip> : null}
                          </p>
                        </div>
                        <div className="flex items-center gap-2">
                          <StatusPill verified={r.verified} superseded={r.superseded} t={t} />
                          <Link to={r.route} className="text-xs font-semibold text-[var(--accent-ink)] hover:underline dark:text-[var(--accent)]">{t.kaOpenSource}</Link>
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>

              <Section title={t.kaFeedback} hint={t.kaFeedbackHint}>
                <div className="grid gap-2 sm:grid-cols-2">
                  <Field label={t.kaFeedbackCategory}>
                    <Select value={feedbackCategory} onChange={(e) => setFeedbackCategory(e.target.value)}>
                      {Object.entries(CATEGORY_KEYS).map(([code, key]) => (
                        <option key={code} value={code}>{tr(t, key)}</option>
                      ))}
                    </Select>
                  </Field>
                  <Field label={t.kaFeedbackComment}>
                    <TextArea value={feedbackComment} maxLength={1000}
                      onChange={(e) => setFeedbackComment(e.target.value)} />
                  </Field>
                </div>
                <div className="mt-2 flex items-center gap-3">
                  <Button type="button" disabled={feedbackBusy} onClick={() => void submitFeedback()}>
                    {t.kaSubmitFeedback}
                  </Button>
                  {feedbackSaved ? (
                    <span role="status" className="inline-flex items-center gap-1 text-sm st-ok">
                      <BadgeCheck aria-hidden className="h-4 w-4" />
                      {t.kaFeedbackSaved}
                    </span>
                  ) : null}
                </div>
              </Section>
            </>
          )}
        </div>
      </div>

      <div className="mt-4">
        <Section title={t.kaCompare} hint={t.kaCompareHint}>
          {documentHits.length < 2 ? <p className="text-sm st-mute">{t.kaCompareEmpty}</p> : (
            <div className="flex flex-col gap-3">
              <div className="grid gap-2 sm:grid-cols-3">
                <Field label={t.kaLeft}>
                  <Select value={leftDoc} onChange={(e) => setLeftDoc(e.target.value)}>
                    <option value="">—</option>
                    {documentHits.map((h) => (
                      <option key={h.sourceId} value={h.sourceId}>{h.title}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.kaRight}>
                  <Select value={rightDoc} onChange={(e) => setRightDoc(e.target.value)}>
                    <option value="">—</option>
                    {documentHits.map((h) => (
                      <option key={h.sourceId} value={h.sourceId}>{h.title}</option>
                    ))}
                  </Select>
                </Field>
                <div className="flex items-end">
                  <Button type="button" variant="secondary" disabled={compareBusy || !leftDoc || !rightDoc || leftDoc === rightDoc}
                    onClick={() => void runCompare()}>
                    {compareBusy ? t.kaComparing : t.kaRunCompare}
                  </Button>
                </div>
              </div>
              {compare ? (
                !compare.supported ? <p className="text-sm st-mute">{t.kaCompareUnsupported}</p> : (
                  <div className="grid gap-3 lg:grid-cols-3">
                    {[
                      [t.kaAdded, compare.added],
                      [t.kaRemoved, compare.removed],
                      [t.kaUnchanged, compare.unchanged.slice(0, 30)],
                    ].map(([label, lines]) => (
                      <div key={String(label)} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
                        <p className="flex items-center justify-between gap-2 text-sm font-semibold">
                          {String(label)}
                          <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.6875rem] st-mute">
                            {formatCount((lines as CompareLine[]).length, lang)}
                          </span>
                        </p>
                        <ul className="mt-1.5 flex max-h-64 flex-col gap-1.5 overflow-y-auto text-xs leading-6">
                          {(lines as CompareLine[]).map((line, i) => (
                            <li key={i} dir="auto" className="border-b border-[var(--border)] pb-1.5 last:border-b-0">
                              {line.pageNumber ? <span className="st-faint">p{line.pageNumber} · </span> : null}
                              {line.text}
                            </li>
                          ))}
                        </ul>
                      </div>
                    ))}
                    {compare.fieldDiffs.length > 0 ? (
                      <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 lg:col-span-3">
                        <p className="text-sm font-semibold">{t.kaFieldDiffs}</p>
                        <ul className="mt-1.5 flex flex-col gap-1 text-xs">
                          {compare.fieldDiffs.map((d, i) => (
                            <li key={i} className="flex flex-wrap items-center gap-1.5">
                              <Chip tone="mute">{d.field}</Chip>
                              <span dir="auto">{d.left ?? '—'}</span>
                              <ArrowRight aria-hidden className="h-3 w-3 text-[var(--ink-3)] rtl:rotate-180" />
                              <span dir="auto">{d.right ?? '—'}</span>
                            </li>
                          ))}
                        </ul>
                      </div>
                    ) : null}
                  </div>
                )
              ) : null}
              {compare?.limitation ? <p className="text-xs st-mute">{compare.limitation}</p> : null}
            </div>
          )}
        </Section>
      </div>
    </Page>
  );
}
