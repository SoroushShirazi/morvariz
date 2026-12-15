// MP24: Document Intelligence Center. Every value comes from authorized
// document APIs; the page never computes a verification state, revision
// winner, or extraction fact. Original file preview reuses the existing
// authorized asset download endpoint.

import { useEffect, useLayoutEffect, useMemo, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { FileText } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload, apiUpload } from '../api/client';
import { formatCount, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Button, Dialog, Empty, ErrorBox, Field, FilePreviewDialog, Page, Pager,
  Pill, SecondaryButton, Section, Select, Skeleton, TextArea, TextInput,
  useMutation, type PillTone,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface DocumentRow {
  documentId: string; assetId: string; orgId: string; title: string; fileName: string;
  contentType: string; sizeBytes: number; family: string; subtype: string;
  classificationSource: string; sourceType: string; processingState: string;
  verificationState: string; declaredRevision?: string | null; documentNumber?: string | null;
  manufacturerId?: string | null; manufacturerName?: string | null;
  productId?: string | null; productName?: string | null;
  languageCode?: string | null; languageBasis?: string | null;
  pageCount: number; blockCount: number; extractedCharCount: number;
  extractionMethod?: string | null; processingVersion?: string | null;
  failureCategory?: string | null; qualityStatus?: string | null;
  assetVersion: number; supersedesAssetId?: string | null;
  isSuperseded: boolean; supersededByDocumentId?: string | null;
  createdAtUtc: string; processedAtUtc?: string | null; caseIds: string[];
}
interface FieldView {
  candidateId: string; fieldKey: string; originalValue?: string | null;
  normalizedValue?: string | null; sourceText?: string | null; pageNumber?: number | null;
  method: string; sourceKind: string; status: string; reviewNote?: string | null;
  reviewedAtUtc?: string | null;
}
interface RelationshipView {
  relationshipId: string; relationshipType: string; targetKind: string; targetId: string;
  targetLabel: string; confidence: string; status: string; evidenceText?: string | null;
  evidencePage?: number | null; method?: string | null; targetStillExists: boolean;
  confirmedByMembershipId?: string | null; confirmedAtUtc?: string | null;
}
interface RunView {
  runId: string; attemptNumber: number; state: string; stage: string; method?: string | null;
  engine?: string | null; engineVersion?: string | null; policyVersion?: string | null;
  startedAtUtc: string; completedAtUtc?: string | null; pageCount: number; blockCount: number;
  charCount: number; resultCode?: string | null; errorCategory?: string | null;
  errorMessage?: string | null; triggeredByMembershipId?: string | null;
}
interface VersionView {
  documentId: string; assetId: string; assetVersion: number; fileName: string;
  sizeBytes: number; sha256: string; declaredRevision?: string | null;
  documentNumber?: string | null; processingState: string; verificationState: string;
  isCurrent: boolean; isSuperseded: boolean; createdAtUtc: string;
}
interface QualityView { checkKey: string; status: string; detail?: string | null }
interface VerificationView {
  verificationId: string; decision: string; scope: string; note?: string | null;
  contentHash: string; declaredRevision?: string | null; reviewerMembershipId: string;
  createdAtUtc: string;
}
interface ClassificationReviewView {
  reviewId: string; proposedFamily?: string | null; proposedSubtype?: string | null;
  source?: string | null; decision: string; finalFamily: string; finalSubtype: string;
  note?: string | null; reviewerMembershipId: string; createdAtUtc: string;
}
interface RevisionConflict {
  kind: string; explanation: string; otherDocumentId?: string | null; otherTitle?: string | null;
}
interface CaseRef { caseId: string; caseNumber?: string | null; route?: string | null }
interface Permissions {
  canReadMetadata: boolean; canReadContent: boolean; canDownload: boolean;
  canProcess: boolean; canReview: boolean; canVerify: boolean;
}
interface Detail {
  document: DocumentRow; sha256: string; summaryText?: string | null; summaryMethod?: string | null;
  failureDetail?: string | null; fields: FieldView[]; relationships: RelationshipView[];
  versions: VersionView[]; runs: RunView[]; qualityChecks: QualityView[];
  verifications: VerificationView[]; classificationReviews: ClassificationReviewView[];
  revisionConflicts: RevisionConflict[]; caseReferences: CaseRef[]; permissions: Permissions;
  officialRevisionNote: string; limitations: string[];
}
interface SearchItem {
  document: DocumentRow; blockId?: string | null; pageNumber?: number | null;
  sectionTitle?: string | null; snippet?: string | null; matchKind: string;
}
interface SearchPage {
  items: SearchItem[]; total: number; page: number; pageSize: number;
  method: string; limitations: string[];
}
interface Stats {
  total: number; unclassified: number; queued: number; processing: number; partial: number;
  failed: number; unsupported: number; completed: number; awaitingVerification: number;
  humanVerified: number; indexed: number; possibleRevisionConflicts: number;
}
interface TextBlock {
  blockId: string; pageNumber: number; ordinal: number; kind: string;
  sectionTitle?: string | null; text: string; charCount: number;
}
interface TextResult {
  documentId: string; runId: string; method?: string | null; pageCount: number;
  blocks: TextBlock[]; truncated: boolean; limitations: string[];
}
interface ComparisonLine { side: string; text: string; pageNumber?: number | null; sectionTitle?: string | null }
interface Comparison {
  supported: boolean; method: string; limitation?: string | null;
  leftDocumentId: string; rightDocumentId: string;
  added: ComparisonLine[]; removed: ComparisonLine[]; unchanged: ComparisonLine[];
  leftPageCount: number; rightPageCount: number; fieldDiffs: { field: string; left?: string | null; right?: string | null }[];
  persisted: boolean;
}

type Tab = 'inventory' | 'search' | 'processing' | 'verification';

const FAMILIES = ['Unclassified', 'Clinical', 'Prescription', 'Technical', 'Manufacturer',
  'ProductDocumentation', 'Manufacturing', 'Quality', 'Training', 'Governance',
  'Commercial', 'Administrative', 'Supporting'];
const SUBTYPES = ['Unknown', 'OrderForm', 'TechnicalSpecification', 'InstructionsForUse',
  'ProductDatasheet', 'SafetyDocument', 'Certificate', 'MaintenanceManual',
  'CalibrationRecord', 'QualityReport', 'InspectionReport', 'WorkInstruction',
  'TrainingMaterial', 'CaseReference', 'Procedure', 'Other'];
const PROCESSING = ['Received', 'Queued', 'Processing', 'Completed', 'Partial', 'Failed', 'Unsupported'];
const VERIFICATION = ['Unverified', 'PendingReview', 'HumanVerified', 'Rejected'];

function dictOf(t: Dict): Record<string, string> { return t as unknown as Record<string, string>; }

function familyLabel(t: Dict, value: string): string {
  const key = `docFamily${value}`;
  return dictOf(t)[key] ?? humanize(value);
}
function subtypeLabel(t: Dict, value: string): string {
  const key = `docSubtype${value}`;
  return dictOf(t)[key] ?? humanize(value);
}
function procLabel(t: Dict, value: string): string {
  const key = `docProc${value}`;
  return dictOf(t)[key] ?? humanize(value);
}
function verifLabel(t: Dict, value: string): string {
  const key = `docVerif${value}`;
  return dictOf(t)[key] ?? humanize(value);
}
function relLabel(t: Dict, value: string): string {
  const map: Record<string, string> = {
    'belongs-to-case': 'docRelBelongsToCase', 'describes-product': 'docRelDescribesProduct',
    'issued-by-manufacturer': 'docRelIssuedByManufacturer', 'is-knowledge-revision': 'docRelIsKnowledgeRevision',
    'links-inventory-item': 'docRelLinksInventoryItem', 'links-equipment': 'docRelLinksEquipment',
    'links-catalog-item': 'docRelLinksCatalogItem', 'is-asset-version': 'docRelIsAssetVersion',
  };
  return dictOf(t)[map[value] ?? ''] ?? humanize(value);
}
function targetLabel(t: Dict, value: string): string {
  const map: Record<string, string> = {
    case: 'docTargetCase', manufacturer: 'docTargetManufacturer', product: 'docTargetProduct',
    'knowledge-document': 'docTargetKnowledgeDocument', 'inventory-item': 'docTargetInventoryItem',
    equipment: 'docTargetEquipment', 'catalog-item': 'docTargetCatalogItem', asset: 'docTargetAsset',
  };
  return dictOf(t)[map[value] ?? ''] ?? humanize(value);
}
function confidenceLabel(t: Dict, value: string): string {
  const map: Record<string, string> = {
    'explicit-database': 'docConfidenceExplicit', 'exact-identifier': 'docConfidenceExact',
    'deterministic-rule': 'docConfidenceRule', suggested: 'docConfidenceSuggested',
    'human-confirmed': 'docConfidenceHuman',
  };
  return dictOf(t)[map[value] ?? ''] ?? humanize(value);
}
function statusLabel(t: Dict, value: string): string {
  const map: Record<string, string> = {
    Proposed: 'docStatusProposed', Confirmed: 'docStatusConfirmed', Rejected: 'docStatusRejected',
  };
  return dictOf(t)[map[value] ?? ''] ?? humanize(value);
}
function checkLabel(t: Dict, value: string): string {  const map: Record<string, string> = {
    'file-readable': 'docCheckFileReadable', 'format-supported': 'docCheckFormatSupported',
    'not-empty': 'docCheckNotEmpty', 'text-available': 'docCheckTextAvailable',
    'page-count-known': 'docCheckPageCountKnown', 'hash-recorded': 'docCheckHashRecorded',
    'metadata-found': 'docCheckMetadataFound', 'revision-found': 'docCheckRevisionFound',
    'duplicate-candidate': 'docCheckDuplicateCandidate', 'partial-extraction': 'docCheckPartialExtraction',
  };
  return dictOf(t)[map[value] ?? ''] ?? humanize(value);
}
function qualityLabel(t: Dict, value?: string | null): string {
  const map: Record<string, string> = {
    PASS: 'docQualityPass', WARNING: 'docQualityWarning', ERROR: 'docQualityError',
    NEEDS_REVIEW: 'docQualityNeedsReview', NOT_SUPPORTED: 'docQualityNotSupported',
    NOT_ASSESSED: 'docQualityNotAssessed',
  };
  return dictOf(t)[map[value ?? ''] ?? ''] ?? (value ? humanize(value) : '—');
}
function limitationLabel(t: Dict, value: string): string {  const map: Record<string, string> = {
    'no-ocr-available': 'docLimNoOcr', 'no-semantic-search': 'docLimNoSemantic',
    'keyword-search-only': 'docLimKeyword', 'table-structure-not-extracted': 'docLimTable',
    'snippets-require-download-permission': 'docLimSnippet',
    'extracted-content-requires-download-permission': 'docLimContent',
    'partial-extraction': 'docLimPartial', 'processing-failed': 'docLimFailed',
    'official-latest-revision-cannot-be-verified': 'docOfficialRevisionNote',
  };
  return dictOf(t)[map[value] ?? ''] ?? value;
}
function languageBasisLabel(t: Dict, value?: string | null): string {
  if (!value) return '—';
  if (value === 'declared-metadata') return dictOf(t).docLanguageDeclared ?? humanize(value);
  if (value === 'human-reviewed') return dictOf(t).docLanguageHuman ?? humanize(value);
  const heuristic = 'unicode-script-heuristic:';
  if (value.startsWith(heuristic))
    return humanize(value.slice(heuristic.length));
  return humanize(value);
}
function fieldLabel(t: Dict, value: string): string {
  const map: Record<string, string> = {
    title: 'docFieldTitle',
    documentNumber: 'docFieldDocumentNumber',
    productCode: 'docFieldProductCode',
    publicationDate: 'docFieldPublicationDate',
    effectiveDate: 'docFieldEffectiveDate',
    expirationDate: 'docFieldExpirationDate',
    manufacturerName: 'docTargetManufacturer',
    productName: 'docTargetProduct',
    language: 'docLanguage',
    'classification.family': 'docFamily',
    'classification.subtype': 'docSubtype',
  };
  const key = map[value];
  return key ? (dictOf(t)[key] ?? humanize(value)) : humanize(value);
}
function humanize(value: string): string {
  return value
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/[-_]/g, ' ')
    .replace(/^./, (c) => c.toUpperCase());
}
function toneFor(value: string): PillTone {
  if (['Completed', 'HumanVerified', 'Confirmed', 'PASS', 'Pass'].includes(value)) return 'ok';
  if (['Partial', 'PendingReview', 'NEEDS_REVIEW', 'WARNING', 'Proposed', 'Queued'].includes(value)) return 'warn';
  if (['Failed', 'Rejected', 'ERROR', 'Unsupported', 'NOT_SUPPORTED'].includes(value)) return 'err';
  if (['Processing'].includes(value)) return 'info';
  return 'mute';
}
function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}
function shortHash(hash: string): string { return hash.length > 16 ? `${hash.slice(0, 12)}…` : hash; }

export function DocumentIntelligencePage() {
  const { orgId, documentId } = useParams();
  return documentId
    ? <DocumentDetailPanel key={documentId} orgId={orgId ?? ''} documentId={documentId} />
    : <DocumentWorkspace key={orgId ?? ''} orgId={orgId ?? ''} />;
}

function DocumentWorkspace({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const initialTab = params.get('tab') as Tab | null;
  const [tab, setTab] = useState<Tab>(
    initialTab && (['inventory', 'search', 'processing', 'verification'] as Tab[]).includes(initialTab)
      ? initialTab : 'inventory');
  const [q, setQ] = useState('');
  const [appliedQ, setAppliedQ] = useState('');
  const [family, setFamily] = useState('');
  const [processing, setProcessing] = useState('');
  const [verification, setVerification] = useState('');
  const [sort, setSort] = useState('createdAtUtc');
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(25);
  const [searchQ, setSearchQ] = useState('');
  const [searchData, setSearchData] = useState<SearchPage | null>(null);
  const [uploadOpen, setUploadOpen] = useState(false);

  const stats = useApi<Stats>(`/orgs/${orgId}/documents/stats`);
  const path = useMemo(() => {
    const p = new URLSearchParams();
    if (appliedQ.trim()) p.set('q', appliedQ.trim());
    if (family) p.set('family', family);
    if (processing) p.set('processingState', processing);
    if (verification) p.set('verificationState', verification);
    if (sort !== 'createdAtUtc') p.set('sort', sort);
    p.set('page', String(page)); p.set('pageSize', String(size));
    return `/orgs/${orgId}/documents?${p.toString()}`;
  }, [orgId, appliedQ, family, processing, verification, sort, page, size]);
  const list = useApi<{ items: DocumentRow[]; total: number }>(path);
  const queue = useApi<DocumentRow[]>(tab === 'processing' ? `/orgs/${orgId}/documents/processing-queue` : null);
  const verifyQueue = useApi<DocumentRow[]>(tab === 'verification' ? `/orgs/${orgId}/documents/verification-queue` : null);
  const mutation = useMutation();

  useEffect(() => {
    const next = params.get('tab') as Tab | null;
    if (next && (['inventory', 'search', 'processing', 'verification'] as Tab[]).includes(next) && next !== tab) setTab(next);
  }, [params, tab]);
  function chooseTab(next: Tab) {
    setTab(next);
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p, { replace: true });
  }

  function applyFilters(event?: FormEvent) {
    event?.preventDefault();
    setAppliedQ(q);
    setPage(1);
  }
  function clearFilters() {
    setQ(''); setAppliedQ(''); setFamily(''); setProcessing(''); setVerification(''); setSort('createdAtUtc'); setPage(1);
  }
  async function runSearch(event: FormEvent) {
    event.preventDefault();
    const query = searchQ.trim();
    if (query.length < 2) return;
    const body = {
      query, family: family || null, processingState: processing || null,
      verificationState: verification || null, caseId: null, manufacturerId: null,
      productId: null, page: 1, pageSize: 20,
    };
    await mutation.run(async () => {
      const result = await api<SearchPage>(`/orgs/${orgId}/documents/search`, {
        method: 'POST', body: JSON.stringify(body),
      });
      setSearchData(result);
    });
  }
  const searchLoading = mutation.busy;

  const tabs: { id: Tab; label: string }[] = [
    { id: 'inventory', label: t.docTabInventory },
    { id: 'search', label: t.docTabSearch },
    { id: 'processing', label: t.docTabProcessing },
    { id: 'verification', label: t.docTabVerification },
  ];

  return (
    <Page
      title={t.docCenter}
      eyebrow={t.documents}
      description={t.docCenterDesc}
      actions={<Button onClick={() => setUploadOpen(true)}>{t.docUpload}</Button>}
    >
      {stats.data ? (
        <div className="mb-4">
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
            <Stat label={t.docStatTotal} value={stats.data.total} />
            <Stat label={t.docStatUnclassified} value={stats.data.unclassified} tone="warn" />
            <Stat label={t.docStatAwaiting} value={stats.data.awaitingVerification} tone="warn" />
            <Stat label={t.docStatFailed} value={stats.data.failed} tone={stats.data.failed > 0 ? 'err' : undefined} />
            <Stat label={t.docStatIndexed} value={stats.data.indexed} tone="ok" />
            <Stat label={t.docStatConflicts} value={stats.data.possibleRevisionConflicts}
              tone={stats.data.possibleRevisionConflicts > 0 ? 'warn' : undefined} />
          </div>
          {stats.data.total > 0 ? (
            <div
              className="mt-2 flex h-1.5 overflow-hidden rounded-full bg-[var(--surface-2)]"
              role="img"
              aria-label={`${t.docStatIndexed}: ${stats.data.indexed} · ${t.docStatAwaiting}: ${stats.data.awaitingVerification} · ${t.docStatFailed}: ${stats.data.failed}`}
            >
              <span className="bg-[var(--ok)]" style={{ width: `${(stats.data.indexed / stats.data.total) * 100}%` }} />
              <span className="bg-[var(--warn)]" style={{ width: `${(stats.data.awaitingVerification / stats.data.total) * 100}%` }} />
              <span className="bg-[var(--err)]" style={{ width: `${(stats.data.failed / stats.data.total) * 100}%` }} />
            </div>
          ) : null}
        </div>
      ) : stats.loading ? <Skeleton lines={2} /> : stats.error ? <ErrorBox error={stats.error} onRetry={stats.refresh} /> : null}

      <SegmentedTabs ariaLabel={t.docCenter} value={tab} onChange={chooseTab} items={tabs} />

      {mutation.error ? <div className="mb-3"><ErrorBox error={mutation.error} /></div> : null}

      {tab === 'inventory' ? (
        <Section title={t.docTabInventory} hint={list.data ? formatCount(list.data.total, lang) : undefined}>
          <form onSubmit={applyFilters} className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
            <div className="grid gap-2 md:grid-cols-2 xl:grid-cols-5">
              <Field label={t.docColTitle}>
                <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} aria-label={t.docSearchPh} />
              </Field>
              <Field label={t.docFilterFamily}>
                <Select value={family} onChange={(e) => { setFamily(e.target.value); setPage(1); }}>
                  <option value="">{t.docAll}</option>
                  {FAMILIES.map((f) => <option key={f} value={f}>{familyLabel(t, f)}</option>)}
                </Select>
              </Field>
              <Field label={t.docFilterProcessing}>
                <Select value={processing} onChange={(e) => { setProcessing(e.target.value); setPage(1); }}>
                  <option value="">{t.docAll}</option>
                  {PROCESSING.map((p) => <option key={p} value={p}>{procLabel(t, p)}</option>)}
                </Select>
              </Field>
              <Field label={t.docFilterVerification}>
                <Select value={verification} onChange={(e) => { setVerification(e.target.value); setPage(1); }}>
                  <option value="">{t.docAll}</option>
                  {VERIFICATION.map((v) => <option key={v} value={v}>{verifLabel(t, v)}</option>)}
                </Select>
              </Field>
              <Field label={t.docFilterSort}>
                <Select value={sort} onChange={(e) => { setSort(e.target.value); setPage(1); }}>
                  <option value="createdAtUtc">{t.docColCreated}</option>
                  <option value="title">{t.docColTitle}</option>
                  <option value="processingState">{t.docColProcessing}</option>
                  <option value="verificationState">{t.docColVerification}</option>
                </Select>
              </Field>
            </div>
            <div className="mt-2 flex flex-wrap items-center justify-end gap-1.5">
              <Button type="submit">{t.docApply}</Button>
              <SecondaryButton type="button" className="!min-h-[40px]" onClick={clearFilters}>{t.docClear}</SecondaryButton>
            </div>
          </form>
          {list.loading && !list.data ? <Skeleton lines={4} /> : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? <Empty>{t.docEmptyInventory}</Empty> : (
            <>
              <div className="hidden max-h-[70vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)] md:block">
                <table className="w-full min-w-[860px] text-sm">
                  <thead>
                    <tr className={tableHeadRow}>
                      <th className={tableHeadCell}>{t.docColTitle}</th>
                      <th className={tableHeadCell}>{t.docColType}</th>
                      <th className={tableHeadCell}>{t.docColRevision}</th>
                      <th className={tableHeadCell}>{t.docColProcessing}</th>
                      <th className={tableHeadCell}>{t.docColVerification}</th>
                      <th className={tableHeadCell}>{t.docColCreated}</th>
                      <th className={tableHeadCell}>{t.docColRelated}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.data.items.map((row) => (
                      <tr key={row.documentId} className="border-b border-[var(--border)] align-top transition-colors last:border-0 hover:bg-[var(--surface-tint)]">
                        <td className="max-w-[320px] p-2">
                          <div className="flex items-start gap-2">
                            <span aria-hidden className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] text-[var(--ink-2)]">
                              <FileText className="h-4 w-4" />
                            </span>
                            <span className="min-w-0">
                              <Link className="font-semibold hover:underline" to={`/org/${orgId}/documents/${row.documentId}`}>
                                {row.title}
                              </Link>
                              <span className="block truncate text-xs st-faint" dir="ltr">{row.fileName}</span>
                              {row.isSuperseded ? <span className="mt-1 inline-block"><Pill tone="warn">{t.docSuperseded}</Pill></span> : null}
                            </span>
                          </div>
                        </td>
                        <td className="p-2">
                          <span className="block">{familyLabel(t, row.family)}</span>
                          <span className="block text-xs st-faint">{subtypeLabel(t, row.subtype)}</span>
                        </td>
                        <td className="p-2 tnum">{row.declaredRevision || '—'}</td>
                        <td className="p-2"><Pill tone={toneFor(row.processingState)}>{procLabel(t, row.processingState)}</Pill></td>
                        <td className="p-2"><Pill tone={toneFor(row.verificationState)}>{verifLabel(t, row.verificationState)}</Pill></td>
                        <td className="p-2 text-xs st-mute">{formatDateTime(row.createdAtUtc, lang)}</td>
                        <td className="tnum p-2 text-xs">{row.caseIds.length}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <ul className="flex flex-col gap-2 md:hidden">
                {list.data.items.map((row) => (
                  <li key={row.documentId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] ps-4">
                    <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[toneFor(row.processingState)]}`} />
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <Link className="flex min-w-0 items-start gap-2 font-semibold hover:underline" to={`/org/${orgId}/documents/${row.documentId}`}>
                        <FileText aria-hidden className="mt-0.5 h-4 w-4 shrink-0 st-faint" />
                        <span className="min-w-0">
                          <span className="block truncate">{row.title}</span>
                          <span className="block truncate text-xs st-faint" dir="ltr">{row.fileName}</span>
                        </span>
                      </Link>
                      <Pill tone={toneFor(row.processingState)}>{procLabel(t, row.processingState)}</Pill>
                    </div>
                    <p className="mt-1 text-xs st-mute">
                      {familyLabel(t, row.family)} · {subtypeLabel(t, row.subtype)}
                      {row.declaredRevision ? ` · ${t.docColRevision}: ${row.declaredRevision}` : ''}
                    </p>
                    <div className="mt-1.5 flex flex-wrap items-center justify-between gap-2">
                      <div className="flex flex-wrap items-center gap-1">
                        <Pill tone={toneFor(row.verificationState)}>{verifLabel(t, row.verificationState)}</Pill>
                        {row.isSuperseded ? <Pill tone="warn">{t.docSuperseded}</Pill> : null}
                      </div>
                      <span className="text-xs st-faint">{formatDateTime(row.createdAtUtc, lang)}</span>
                    </div>
                  </li>
                ))}
              </ul>
              <Pager page={page} pages={Math.max(1, Math.ceil(list.data.total / size))} size={size}
                prevLabel={t.prevPage} nextLabel={t.nextPage} sizeLabel={t.pageSize}
                onPrev={() => setPage((p) => Math.max(1, p - 1))}
                onNext={() => setPage((p) => p + 1)}
                onSizeChange={(next) => { setSize(next); setPage(1); }} />
            </>
          )}
        </Section>
      ) : null}

      {tab === 'search' ? (
        <Section title={t.docTabSearch} hint={t.docSearchHint}>
          <form onSubmit={runSearch} className="mb-3 flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row">
            <TextInput value={searchQ} onChange={(e) => setSearchQ(e.target.value)}
              placeholder={t.docSearchPh} aria-label={t.docSearchPh} maxLength={120} className="flex-1" />
            <Button type="submit" disabled={searchQ.trim().length < 2 || mutation.busy}>
              {t.docSearchRun}
            </Button>
          </form>
          {searchLoading ? <Skeleton lines={3} /> : mutation.error ? <ErrorBox error={mutation.error} /> : null}
          {searchData ? (
            searchData.items.length === 0 ? <Empty>{t.docSearchNone}</Empty> : (
              <>
                <p className="mb-2 text-xs st-faint">{t.docSearchMethod}: <span className="tnum">{searchData.method}</span></p>
                <ul className="flex flex-col gap-2">
                  {searchData.items.map((item) => (
                    <li key={item.document.documentId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
                      <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--info)]" />
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <Link className="font-semibold hover:underline" to={`/org/${orgId}/documents/${item.document.documentId}`}>
                          {item.document.title}
                        </Link>
                        <div className="flex flex-wrap gap-1">
                          <Pill tone="info">{humanize(item.matchKind)}</Pill>
                          <Pill tone={toneFor(item.document.processingState)}>{procLabel(t, item.document.processingState)}</Pill>
                          <Pill tone={toneFor(item.document.verificationState)}>{verifLabel(t, item.document.verificationState)}</Pill>
                        </div>
                      </div>
                      <p className="mt-1 text-xs st-faint">{familyLabel(t, item.document.family)} · {item.document.fileName}</p>
                      {item.snippet ? (
                        <p className="mt-1.5 text-sm" dir="auto">
                          {item.pageNumber ? <span className="me-2 text-xs st-mute">{t.docPage} {item.pageNumber}</span> : null}
                          {item.snippet}
                        </p>
                      ) : null}
                    </li>
                  ))}
                </ul>
              </>
            )
          ) : null}
        </Section>
      ) : null}

      {tab === 'processing' ? (
        <Section title={t.docTabProcessing} hint={t.docProcessingHint}>
          {queue.loading && !queue.data ? <Skeleton lines={3} /> : queue.error ? <ErrorBox error={queue.error} onRetry={queue.refresh} /> : !queue.data || queue.data.length === 0 ? <Empty>{t.docEmptyProcessing}</Empty> : (
            <ul className="flex flex-col gap-2">
              {queue.data.map((row) => (
                <li key={row.documentId} className="relative flex flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
                  <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[toneFor(row.processingState)]}`} />
                  <div className="flex min-w-0 items-start gap-2">
                    <FileText aria-hidden className="mt-0.5 h-4 w-4 shrink-0 st-faint" />
                    <div className="min-w-0">
                      <Link className="font-semibold hover:underline" to={`/org/${orgId}/documents/${row.documentId}`}>{row.title}</Link>
                      <p className="truncate text-xs st-faint">{row.fileName} · {row.failureCategory ?? row.extractionMethod ?? '—'}</p>
                    </div>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    <Pill tone={toneFor(row.processingState)}>{procLabel(t, row.processingState)}</Pill>
                    <Pill tone={toneFor(row.verificationState)}>{verifLabel(t, row.verificationState)}</Pill>
                    <SecondaryButton onClick={() => mutation.run(
                      () => api(`/documents/${row.documentId}/process`, { method: 'POST', body: '{}' }),
                      queue.refresh)}>{t.docRetry}</SecondaryButton>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Section>
      ) : null}

      {tab === 'verification' ? (
        <Section title={t.docTabVerification} hint={t.docVerificationHint}>
          {verifyQueue.loading && !verifyQueue.data ? <Skeleton lines={3} /> : verifyQueue.error ? <ErrorBox error={verifyQueue.error} onRetry={verifyQueue.refresh} /> : !verifyQueue.data || verifyQueue.data.length === 0 ? <Empty>{t.docEmptyVerification}</Empty> : (
            <ul className="flex flex-col gap-2">
              {verifyQueue.data.map((row) => (
                <li key={row.documentId} className="relative flex flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
                  <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[toneFor(row.verificationState)]}`} />
                  <div className="flex min-w-0 items-start gap-2">
                    <FileText aria-hidden className="mt-0.5 h-4 w-4 shrink-0 st-faint" />
                    <div className="min-w-0">
                      <Link className="font-semibold hover:underline" to={`/org/${orgId}/documents/${row.documentId}`}>{row.title}</Link>
                      <p className="truncate text-xs st-faint">{familyLabel(t, row.family)} · {subtypeLabel(t, row.subtype)} · {row.fileName}</p>
                    </div>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    <Pill tone={toneFor(row.qualityStatus ?? '')}>{qualityLabel(t, row.qualityStatus)}</Pill>
                    <Pill tone={toneFor(row.verificationState)}>{verifLabel(t, row.verificationState)}</Pill>
                    <Link className="text-sm font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 dark:text-[var(--accent)]" to={`/org/${orgId}/documents/${row.documentId}`}>{t.docOpen}</Link>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Section>
      ) : null}

      {uploadOpen ? <UploadDialog orgId={orgId} onClose={() => setUploadOpen(false)}
        onDone={() => { setUploadOpen(false); stats.refresh(); list.refresh(); chooseTab('inventory'); }} /> : null}
    </Page>
  );
}

function Stat({ label, value, tone }: { label: string; value: number; tone?: PillTone }) {
  const { lang } = useLang();
  const accent = statAccent[tone ?? 'info'];
  return (
    <div className="relative h-full overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${accent}`} />
      <p className="ps-2 text-[11px] font-semibold st-mute">{label}</p>
      <p className={`tnum ps-2 mt-1 text-xl font-bold sm:text-2xl ${tone === 'err' ? 'text-[var(--err)]' : tone === 'warn' ? 'text-[var(--warn)]' : ''}`}>
        {formatCount(value, lang)}
      </p>
    </div>
  );
}

function UploadDialog({ orgId, onClose, onDone }: { orgId: string; onClose: () => void; onDone: () => void }) {
  const { t } = useLang();
  const [file, setFile] = useState<File | null>(null);
  const [family, setFamily] = useState('');
  const [subtype, setSubtype] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!file) return;
    setBusy(true); setError(null);
    try {
      const params = new URLSearchParams();
      if (family) params.set('family', family);
      if (subtype) params.set('subtype', subtype);
      const form = new FormData();
      form.append('file', file);
      await apiUpload(`/orgs/${orgId}/documents?${params.toString()}`, form);
      onDone();
    } catch (err) { setError(err); }
    finally { setBusy(false); }
  }

  return (
    <Dialog title={t.docUploadTitle} onClose={onClose}>
      <form onSubmit={submit} className="flex flex-col gap-3">
        <Field label={t.docFile}>
          <input type="file" required onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            accept=".pdf,.txt,.docx,application/pdf,text/plain,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            className="block w-full text-sm" />
        </Field>
        <Field label={t.docFamily}>
          <Select value={family} onChange={(e) => setFamily(e.target.value)}>
            <option value="">{t.docAll}</option>
            {FAMILIES.map((f) => <option key={f} value={f}>{familyLabel(t, f)}</option>)}
          </Select>
        </Field>
        <Field label={t.docSubtype}>
          <Select value={subtype} onChange={(e) => setSubtype(e.target.value)}>
            <option value="">{t.docAll}</option>
            {SUBTYPES.map((s) => <option key={s} value={s}>{subtypeLabel(t, s)}</option>)}
          </Select>
        </Field>
        {error ? <ErrorBox error={error} /> : null}
        <div className="flex justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose} disabled={busy}>{t.cancel}</SecondaryButton>
          <Button type="submit" disabled={busy || !file}>{t.docUploadSubmit}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function DocumentDetailPanel({ orgId, documentId }: { orgId: string; documentId: string }) {
  const { t, lang } = useLang();
  const detailApi = useApi<Detail>(`/documents/${documentId}`);
  const detail = detailApi.data;
  const text = useApi<TextResult>(detail?.permissions.canReadContent ? `/documents/${documentId}/text?take=800` : null);
  const [preview, setPreview] = useState<{ url: string; name: string; contentType: string } | null>(null);
  const [previewError, setPreviewError] = useState<unknown>(null);
  const [activePage, setActivePage] = useState<number | null>(null);
  const [otherId, setOtherId] = useState('');
  const [comparison, setComparison] = useState<Comparison | null>(null);
  const [compareError, setCompareError] = useState<unknown>(null);
  const [compareBusy, setCompareBusy] = useState(false);
  const [reviewTarget, setReviewTarget] = useState<{ candidate: FieldView; decision: string } | null>(null);
  const [corrected, setCorrected] = useState('');
  const [reviewNote, setReviewNote] = useState('');
  const [classFamily, setClassFamily] = useState('');
  const [classSubtype, setClassSubtype] = useState('');
  const [classNote, setClassNote] = useState('');
  const [verifyNote, setVerifyNote] = useState('');
  const mutation = useMutation();
  const textRef = useRef<HTMLDivElement | null>(null);
  const pageNumbers = useMemo(
    () => Array.from(new Set((text.data?.blocks ?? []).map((b) => b.pageNumber))).sort((a, b) => a - b),
    [text.data],
  );

  useEffect(() => () => { if (preview?.url) URL.revokeObjectURL(preview.url); }, [preview]);
  useEffect(() => {
    if (!detail) return;
    setClassFamily(detail.document.family);
    setClassSubtype(detail.document.subtype);
  }, [detail?.document.documentId, detail?.document.family, detail?.document.subtype]);

  async function openPreview() {
    if (!detail) return;
    setPreviewError(null);
    try {
      const blob = await apiDownload(`/files/${detail.document.assetId}/content`);
      if (preview?.url) URL.revokeObjectURL(preview.url);
      setPreview({ url: URL.createObjectURL(blob), name: detail.document.fileName, contentType: detail.document.contentType });
    } catch (err) { setPreviewError(err); }
  }

  async function compare() {
    if (!otherId) return;
    setCompareBusy(true); setCompareError(null); setComparison(null);
    try {
      setComparison(await api<Comparison>(`/documents/${documentId}/compare?other=${otherId}`));
    } catch (err) { setCompareError(err); }
    finally { setCompareBusy(false); }
  }

  if (detailApi.loading && !detail) return <Page title={t.docCenter}><Skeleton lines={6} /></Page>;
  if (detailApi.error) return <Page title={t.docCenter}><ErrorBox error={detailApi.error} onRetry={detailApi.refresh} /></Page>;
  if (!detail) return <Page title={t.docCenter}><Empty>{t.docNotProcessed}</Empty></Page>;

  const doc = detail.document;
  const contentVisible = detail.permissions.canReadContent;
  const blockedBlocks = activePage === null ? text.data?.blocks ?? [] : (text.data?.blocks ?? []).filter((b) => b.pageNumber === activePage);

  return (
    <Page
      title={doc.title}
      eyebrow={<Link className="underline" to={`/org/${orgId}/documents`}>{t.docDetailBack}</Link>}
      description={`${familyLabel(t, doc.family)} · ${subtypeLabel(t, doc.subtype)} · ${doc.fileName}`}
      actions={
        <>
          {contentVisible ? <Button onClick={() => void openPreview()}>{t.docOpenOriginal}</Button> : null}
          {detail.permissions.canProcess ? <SecondaryButton onClick={() => mutation.run(
            () => api(`/documents/${documentId}/process`, { method: 'POST', body: '{}' }), detailApi.refresh)}>
            {t.docRetry}
          </SecondaryButton> : null}
        </>
      }
    >
      {previewError ? <div className="mb-3"><ErrorBox error={previewError} /></div> : null}
      {mutation.error ? <div className="mb-3"><ErrorBox error={mutation.error} /></div> : null}

      <div className="mb-4 flex flex-wrap gap-1.5">
        <Pill tone={toneFor(doc.processingState)}>{procLabel(t, doc.processingState)}</Pill>
        <Pill tone={toneFor(doc.verificationState)}>{verifLabel(t, doc.verificationState)}</Pill>
        <Pill tone={toneFor(doc.qualityStatus ?? '')}>{qualityLabel(t, doc.qualityStatus)}</Pill>
        <Pill tone="mute">{t.docColSource}: {humanize(doc.sourceType)}</Pill>
        {doc.declaredRevision ? <Pill tone="info">{t.docColRevision}: {doc.declaredRevision}</Pill> : null}
        {doc.isSuperseded ? <Pill tone="warn">{t.docSuperseded}</Pill> : null}
      </div>

      {!contentVisible ? (
        <div className="mb-4 rounded-[var(--r-md)] border border-[var(--warn)] p-3 text-sm">{t.docNoContentPermission}</div>
      ) : null}
      {doc.processingState === 'Unsupported' ? (
        <div className="mb-4 rounded-[var(--r-md)] border border-[var(--warn)] p-3 text-sm">{t.docNotSupported}</div>
      ) : null}

      <div className="grid gap-4 xl:grid-cols-2">
        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.docSectionIdentity} hint={t.docSectionIdentityHint}>
            <dl className="grid gap-x-4 gap-y-1.5 text-sm sm:grid-cols-2">
              <Fact label={t.docFileType} value={doc.contentType} ltr />
              <Fact label={t.docSize} value={formatBytes(doc.sizeBytes)} />
              <Fact label={t.docColCreated} value={formatDateTime(doc.createdAtUtc, lang)} />
              <Fact label={t.docSha} value={shortHash(detail.sha256)} ltr />
              <Fact label={t.docPages} value={String(doc.pageCount)} />
              <Fact label={t.docBlocks} value={String(doc.blockCount)} />
              <Fact label={t.docChars} value={String(doc.extractedCharCount)} />
              <Fact label={t.docMethod} value={doc.extractionMethod ?? '—'} />
              <Fact label={t.docColRevision} value={doc.declaredRevision ?? '—'} />
              <Fact label={t.docLanguage} value={doc.languageCode ?? '—'} />
              <Fact label={doc.languageCode ? t.docLanguageBasis : t.docScriptHint}
                value={languageBasisLabel(t, doc.languageBasis)} />
              <Fact label={t.docColRelated} value={doc.caseIds.length ? String(doc.caseIds.length) : '—'} />
            </dl>
            {doc.failureCategory ? (
              <p className="mt-2 rounded-[var(--r-sm)] border border-[var(--warn)] p-2 text-xs">
                <strong>{humanize(doc.failureCategory)}</strong>: {detail.failureDetail ?? doc.failureCategory}
              </p>
            ) : null}
            {detail.revisionConflicts.length > 0 ? (
              <ul className="mt-2 flex flex-col gap-1">
                {detail.revisionConflicts.map((c, i) => (
                  <li key={`${c.kind}-${i}`} className="rounded-[var(--r-sm)] border border-[var(--warn)] p-2 text-xs">
                    <strong>{humanize(c.kind)}</strong>: {c.explanation}
                    {c.otherDocumentId ? (
                      <Link className="ms-1 underline" to={`/org/${orgId}/documents/${c.otherDocumentId}`}>
                        {c.otherTitle ?? c.otherDocumentId}
                      </Link>
                    ) : null}
                  </li>
                ))}
              </ul>
            ) : null}
            <p className="mt-2 text-xs st-mute">{t.docOfficialRevisionNote}</p>
          </Section>

          <Section title={t.docSectionExtraction} hint={t.docSummaryExtractive}>
            {contentVisible && detail.summaryText ? (
              <p className="whitespace-pre-wrap text-sm" dir="auto">{detail.summaryText}</p>
            ) : <Empty>{t.docSummaryNone}</Empty>}
            {detail.summaryMethod ? <p className="mt-2 text-xs st-faint">{t.docMethod}: <span className="tnum">{detail.summaryMethod}</span></p> : null}
          </Section>

          <Section title={t.docSectionFields} hint={detail.fields.length === 0 ? t.docNoFields : undefined}>
            {!contentVisible ? <Empty>{t.docContentRestricted}</Empty> : detail.fields.length === 0 ? <Empty>{t.docNoFields}</Empty> : (
              <ul className="flex flex-col gap-2">
                {detail.fields.map((field) => {
                  const fieldTone: PillTone = field.status === 'Accepted' || field.status === 'Corrected'
                    ? 'ok' : field.status === 'Rejected' ? 'err' : 'warn';
                  return (
                    <li key={field.candidateId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 ps-3.5 shadow-[var(--shadow-1)]">
                      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[fieldTone]}`} />
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <span className="flex min-w-0 items-baseline gap-2">
                          <span className="text-sm font-semibold">{fieldLabel(t, field.fieldKey)}</span>
                          <span className="tnum truncate rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] st-faint" dir="ltr">{field.fieldKey}</span>
                        </span>
                        <Pill tone={fieldTone}>{humanize(field.status)}</Pill>
                      </div>
                      <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
                        <p className="text-[10px] font-semibold st-faint">{t.docNormalizedValue}</p>
                        <p className="mt-0.5 break-words text-base font-semibold" dir="auto">{field.normalizedValue ?? '—'}</p>
                      </div>
                      <div className="mt-1.5 grid gap-x-3 gap-y-1 text-xs sm:grid-cols-2">
                        <div>
                          <p className="text-[10px] st-faint">{t.docOriginalValue}</p>
                          <p className="break-words" dir="auto">{field.originalValue ?? '—'}</p>
                        </div>
                        <div className="flex flex-wrap items-center gap-1.5">
                          <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] st-faint">
                            {t.docPage}: {field.pageNumber ? (
                              <button type="button" className="underline" onClick={() => {
                                setActivePage(field.pageNumber ?? null);
                                textRef.current?.scrollIntoView({ block: 'start' });
                              }}>{field.pageNumber}</button>
                            ) : '—'}
                          </span>
                          <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] st-faint">
                            {t.docFieldMethod}: {field.method}
                          </span>
                        </div>
                      </div>
                      {detail.permissions.canReview && field.status === 'Proposed' ? (
                        <div className="mt-2 flex flex-wrap gap-1">
                          <MiniButton disabled={mutation.busy} onClick={() => void actOnField(field.candidateId, 'Accept')}>{t.docAccept}</MiniButton>
                          <MiniButton disabled={mutation.busy} onClick={() => { setReviewTarget({ candidate: field, decision: 'Correct' }); setCorrected(field.normalizedValue ?? field.originalValue ?? ''); setReviewNote(''); }}>{t.docCorrect}</MiniButton>
                          <MiniButton disabled={mutation.busy} onClick={() => void actOnField(field.candidateId, 'Reject')}>{t.docReject}</MiniButton>
                        </div>
                      ) : null}
                    </li>
                  );
                })}
              </ul>
            )}
          </Section>

          <div ref={textRef}>
            <Section title={t.docSectionText} hint={`${text.data?.blocks.length ?? 0} / ${text.data?.pageCount ?? doc.pageCount}`}>
              {!contentVisible ? <Empty>{t.docContentRestricted}</Empty> : text.loading ? <Skeleton lines={4} /> : text.error ? (
                <ErrorBox error={text.error} onRetry={text.refresh} />
              ) : !text.data || text.data.blocks.length === 0 ? <Empty>{t.docNotProcessed}</Empty> : (
                <>
                  {pageNumbers.length > 1 ? (
                    <div className="mb-2 flex flex-wrap gap-1">
                      <MiniButton onClick={() => setActivePage(null)}>{t.docAll}</MiniButton>
                      {pageNumbers.map((p) => (
                        <MiniButton key={p} active={activePage === p} onClick={() => setActivePage(p)}>{p}</MiniButton>
                      ))}
                    </div>
                  ) : null}
                  <div className="max-h-[520px] overflow-y-auto rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                    {blockedBlocks.map((block) => (
                      <div key={block.blockId} className="mb-2 border-b border-[var(--border)] pb-2 last:border-0">
                        <div className="flex items-center gap-2 text-[0.65rem] st-faint">
                          <span className="tnum">{t.docPage} {block.pageNumber}</span>
                          <span>{humanize(block.kind)}</span>
                          {block.sectionTitle ? <span className="truncate">{block.sectionTitle}</span> : null}
                        </div>
                        <p className="mt-0.5 whitespace-pre-wrap text-sm" dir="auto">{block.text}</p>
                      </div>
                    ))}
                  </div>
                  {text.data.truncated ? <p className="mt-1 text-xs st-mute">{t.docLimPartial}</p> : null}
                  <p className="mt-1 text-xs st-faint">{t.docMethod}: <span className="tnum">{text.data.method ?? '—'}</span></p>
                </>
              )}
            </Section>
          </div>
        </div>

        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.docSectionVerification} hint={t.docVerificationHint}>
            {detail.permissions.canVerify ? (
              <div className="mb-3 flex flex-col gap-2">
                <Field label={t.docVerifyNote}>
                  <TextInput value={verifyNote} onChange={(e) => setVerifyNote(e.target.value)} maxLength={1000} />
                </Field>
                <div className="flex flex-wrap gap-1.5">
                  <Button onClick={() => void verify('Verified')}>{t.docVerify}</Button>
                  <SecondaryButton onClick={() => void verify('Rejected')}>{t.docRejectDoc}</SecondaryButton>
                </div>
              </div>
            ) : null}
            {detail.verifications.length === 0 ? <Empty>{t.docNoVerifications}</Empty> : (
              <ul className="flex flex-col gap-1.5">
                {detail.verifications.map((v) => (
                  <li key={v.verificationId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                    <div className="flex flex-wrap items-center justify-between gap-1">
                      <Pill tone={toneFor(v.decision)}>{humanize(v.decision)}</Pill>
                      <span className="st-faint">{formatDateTime(v.createdAtUtc, lang)}</span>
                    </div>
                    <p className="mt-1">{t.docVerificationScope}: {humanize(v.scope)} · <span className="tnum" dir="ltr">{shortHash(v.contentHash)}</span></p>
                    {v.note ? <p className="mt-1">{v.note}</p> : null}
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.docSectionClassification} hint={t.docClassifyHint}>
            {detail.permissions.canReview ? (
              <div className="grid gap-2">
                <Field label={t.docFamily}>
                  <Select value={classFamily} onChange={(e) => setClassFamily(e.target.value)}>
                    {FAMILIES.map((f) => <option key={f} value={f}>{familyLabel(t, f)}</option>)}
                  </Select>
                </Field>
                <Field label={t.docSubtype}>
                  <Select value={classSubtype} onChange={(e) => setClassSubtype(e.target.value)}>
                    {SUBTYPES.map((s) => <option key={s} value={s}>{subtypeLabel(t, s)}</option>)}
                  </Select>
                </Field>
                <Field label={t.docReviewNote}>
                  <TextInput value={classNote} onChange={(e) => setClassNote(e.target.value)} maxLength={500} />
                </Field>
                <SecondaryButton onClick={() => mutation.run(() => api(`/documents/${documentId}/classify`, {
                  method: 'POST',
                  body: JSON.stringify({ family: classFamily, subtype: classSubtype, note: classNote || null }),
                }), detailApi.refresh)}>{t.docClassifySave}</SecondaryButton>
              </div>
            ) : <p className="text-sm">{familyLabel(t, doc.family)} · {subtypeLabel(t, doc.subtype)}</p>}
            {detail.classificationReviews.length > 0 ? (
              <ul className="mt-3 flex flex-col gap-1 text-xs">
                {detail.classificationReviews.map((r) => (
                  <li key={r.reviewId} className="border-t border-[var(--border)] pt-1">
                    {familyLabel(t, r.finalFamily)} · {subtypeLabel(t, r.finalSubtype)} · {humanize(r.decision)}
                    <span className="ms-2 st-faint">{formatDateTime(r.createdAtUtc, lang)}</span>
                  </li>
                ))}
              </ul>
            ) : null}
          </Section>

          <Section title={t.docSectionRelationships} hint={t.docSectionRelationshipsHint}>
            {detail.relationships.length === 0 ? <Empty>{t.docNoRelationships}</Empty> : (
              <ul className="flex flex-col gap-2">
                {detail.relationships.map((rel) => (
                  <li key={rel.relationshipId} className="rounded-[var(--r-md)] border border-[var(--border)] p-2 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-1">
                      <span className="font-semibold">{relLabel(t, rel.relationshipType)} → {targetLabel(t, rel.targetKind)}</span>
                      <Pill tone={toneFor(rel.status)}>{statusLabel(t, rel.status)}</Pill>
                    </div>
                    <p className="mt-1 text-xs">{rel.targetLabel}{!rel.targetStillExists ? ` · ${t.docTargetMissing}` : ''}</p>
                    <p className="text-xs st-faint">{t.docRelConfidence}: {confidenceLabel(t, rel.confidence)}</p>
                    {rel.evidenceText ? <p className="mt-1 text-xs" dir="auto">{rel.evidencePage ? `${t.docPage} ${rel.evidencePage}: ` : ''}{rel.evidenceText}</p> : null}
                    <div className="mt-1 flex flex-wrap items-center gap-2 text-xs">
                      <TargetLink orgId={orgId} rel={rel} label={t.docOpen} />
                      {detail.permissions.canReview && rel.status === 'Proposed' ? (
                        <>
                          <button className="underline disabled:opacity-50" disabled={mutation.busy} onClick={() => void reviewRelationship(rel.relationshipId, 'Confirm')}>{t.docConfirm}</button>
                          <button className="underline disabled:opacity-50" disabled={mutation.busy} onClick={() => void reviewRelationship(rel.relationshipId, 'Reject')}>{t.docRejectRel}</button>
                        </>
                      ) : null}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.docSectionVersions} hint={t.docSectionVersionsHint}>
            {detail.versions.length <= 1 ? <Empty>{t.docVersionsNone}</Empty> : (
              <ul className="mb-3 flex flex-col gap-1.5">
                {detail.versions.map((v) => (
                  <li key={v.assetId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-sm">
                    <div className="min-w-0">
                      <span className="tnum font-semibold">v{v.assetVersion}</span>{' '}
                      {v.documentId ? <Link className="underline" to={`/org/${orgId}/documents/${v.documentId}`}>{v.fileName}</Link> : <span>{v.fileName}</span>}
                      <span className="block text-xs st-faint tnum" dir="ltr">{shortHash(v.sha256)} · {formatBytes(v.sizeBytes)}</span>
                    </div>
                    <div className="flex flex-wrap items-center gap-1">
                      {v.isCurrent ? <Pill tone="ok">{t.docCurrent}</Pill> : null}
                      {v.isSuperseded ? <Pill tone="warn">{t.docSuperseded}</Pill> : null}
                      <Pill tone={toneFor(v.processingState)}>{procLabel(t, v.processingState)}</Pill>
                      <Pill tone={toneFor(v.verificationState)}>{verifLabel(t, v.verificationState)}</Pill>
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.docSectionComparison} hint={t.docComparisonTransient}>
            <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
              <Field label={t.docCompareWith}>
                <Select value={otherId} onChange={(e) => setOtherId(e.target.value)}>
                  <option value="">{t.docSelectVersion}</option>
                  {detail.versions.filter((v) => v.documentId && v.documentId !== documentId).map((v) => (
                    <option key={v.assetId} value={v.documentId}>v{v.assetVersion} · {v.fileName}</option>
                  ))}
                </Select>
              </Field>
              <SecondaryButton onClick={() => void compare()} disabled={!otherId || compareBusy}>{t.docCompare}</SecondaryButton>
            </div>
            {compareError ? <div className="mt-2"><ErrorBox error={compareError} /></div> : null}
            {comparison ? (
              <div className="mt-3 text-sm">
                {!comparison.supported ? <p className="text-[var(--warn)]">{t.docComparisonUnsupported}</p> : (
                  <>
                    <p className="text-xs st-faint">{t.docMethod}: <span className="tnum">{comparison.method}</span>{comparison.limitation ? ` · ${comparison.limitation}` : ''}</p>
                    <CompareGroup title={t.docAdded} lines={comparison.added} tone="ok" />
                    <CompareGroup title={t.docRemoved} lines={comparison.removed} tone="err" />
                    <CompareGroup title={t.docUnchanged} lines={comparison.unchanged.slice(0, 40)} tone="mute" />
                    {comparison.fieldDiffs.length > 0 ? (
                      <div className="mt-2">
                        <p className="text-xs font-semibold">{t.docFieldDiffs}</p>
                        <ul className="mt-1 flex flex-col gap-1 text-xs">
                          {comparison.fieldDiffs.map((d) => (
                            <li key={d.field} className="tnum" dir="ltr">{d.field}: {d.left ?? '—'} → {d.right ?? '—'}</li>
                          ))}
                        </ul>
                      </div>
                    ) : null}
                  </>
                )}
              </div>
            ) : null}
          </Section>

          <Section title={t.docSectionQuality} hint={t.docSectionQualityHint}>
            {detail.qualityChecks.length === 0 ? <Empty>{t.docNoQuality}</Empty> : (
              <ul className="flex flex-col gap-1 text-sm">
                {detail.qualityChecks.map((q) => (
                  <li key={q.checkKey} className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border)] pb-1 last:border-0">
                    <span>{checkLabel(t, q.checkKey)}</span>
                    <span className="flex items-center gap-2">
                      {q.detail ? <span className="text-xs st-faint" dir="auto">{q.detail}</span> : null}
                      <Pill tone={toneFor(q.status)}>{qualityLabel(t, q.status)}</Pill>
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.docSectionRuns} hint={t.docSectionRunsHint}>
            {detail.runs.length === 0 ? <Empty>{t.docNoRuns}</Empty> : (
              <ul className="flex flex-col gap-1.5 text-xs">
                {detail.runs.map((run) => (
                  <li key={run.runId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                    <div className="flex flex-wrap items-center justify-between gap-1">
                      <span className="tnum font-semibold">{t.docRunsAttempt} {run.attemptNumber}</span>
                      <Pill tone={toneFor(run.state)}>{humanize(run.state)}</Pill>
                    </div>
                    <p className="mt-1 st-faint">{run.method ?? '—'}{run.engine ? ` · ${run.engine} ${run.engineVersion ?? ''}` : ''}</p>
                    <p className="tnum st-faint">{formatDateTime(run.startedAtUtc, lang)} → {run.completedAtUtc ? formatDateTime(run.completedAtUtc, lang) : '—'}</p>
                    {run.errorMessage ? <p className="mt-1 text-[var(--err)]">{run.errorCategory}: {run.errorMessage}</p> : null}
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.docLimitations} hint={t.docLimitationsHint}>
            <ul className="list-disc ps-4 text-xs st-mute">
              {detail.limitations.map((l) => <li key={l}>{limitationLabel(t, l)}</li>)}
            </ul>
          </Section>
        </div>
      </div>

      {reviewTarget ? (
        <Dialog title={`${t.docCorrect}: ${humanize(reviewTarget.candidate.fieldKey)}`} onClose={() => setReviewTarget(null)}>
          <div className="flex flex-col gap-2">
            <Field label={t.docCorrectedValue}>
              <TextInput value={corrected} onChange={(e) => setCorrected(e.target.value)} maxLength={300} />
            </Field>
            <Field label={t.docReviewNote}>
              <TextArea value={reviewNote} onChange={(e) => setReviewNote(e.target.value)} maxLength={500} rows={2} />
            </Field>
            <div className="flex justify-end gap-2">
              <SecondaryButton onClick={() => setReviewTarget(null)}>{t.cancel}</SecondaryButton>
              <Button onClick={() => {
                void actOnField(reviewTarget.candidate.candidateId, 'Correct', corrected, reviewNote)
                  .then(() => setReviewTarget(null));
              }}>{t.docApply}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {preview ? <FilePreviewDialog file={preview} onClose={() => setPreview(null)} /> : null}
    </Page>
  );

  async function actOnField(candidateId: string, decision: string, value?: string, note?: string) {
    await mutation.run(() => api(`/documents/${documentId}/fields/${candidateId}/review`, {
      method: 'POST',
      body: JSON.stringify({ decision, correctedValue: value ?? null, note: note ?? null }),
    }), detailApi.refresh);
  }
  async function reviewRelationship(relationshipId: string, decision: string) {
    await mutation.run(() => api(`/documents/${documentId}/relationships/${relationshipId}/review`, {
      method: 'POST', body: JSON.stringify({ decision, note: reviewNote || null }),
    }), detailApi.refresh);
  }
  async function verify(decision: string) {
    await mutation.run(() => api(`/documents/${documentId}/verify`, {
      method: 'POST', body: JSON.stringify({ decision, note: verifyNote || null, scope: 'document-identity' }),
    }), detailApi.refresh);
    setVerifyNote('');
  }
}

function Fact({ label, value, ltr }: { label: string; value: string; ltr?: boolean }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs st-faint">{label}</dt>
      <dd className={`truncate text-sm ${ltr ? 'tnum' : ''}`} dir={ltr ? 'ltr' : undefined}>{value}</dd>
    </div>
  );
}

function MiniButton({ children, onClick, active, disabled }: { children: ReactNode; onClick: () => void; active?: boolean; disabled?: boolean }) {
  return (
    <button type="button" onClick={onClick} disabled={disabled}
      className={`min-h-[44px] rounded-[var(--r-pill)] border px-3 text-xs font-semibold transition-colors disabled:opacity-50 ${
        active ? 'border-[var(--accent)] bg-[var(--accent)] text-[var(--on-accent)]' : 'border-[var(--border-strong)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]'
      }`}>{children}</button>
  );
}

function CompareGroup({ title, lines, tone }: { title: string; lines: ComparisonLine[]; tone: PillTone }) {
  if (lines.length === 0) return null;
  return (
    <div className="mt-2">
      <p className="mb-1 flex items-center gap-1 text-xs font-semibold"><Pill tone={tone}>{title}</Pill> <span className="tnum">{lines.length}</span></p>
      <ul className="max-h-48 overflow-y-auto text-xs">
        {lines.map((line, i) => (
          <li key={`${line.side}-${i}`} className="border-b border-[var(--border)] py-0.5" dir="auto">
            {line.pageNumber ? <span className="me-1 st-faint tnum">p{line.pageNumber}</span> : null}
            {line.text}
          </li>
        ))}
      </ul>
    </div>
  );
}

function TargetLink({ orgId, rel, label }: { orgId: string; rel: RelationshipView; label: string }) {
  const to = useMemo(() => {
    switch (rel.targetKind) {
      case 'case': return `/org/${orgId}/cases/${rel.targetId}`;
      case 'catalog-item': return `/org/${orgId}/catalog/${rel.targetId}`;
      case 'inventory-item': return `/org/${orgId}/inventory`;
      case 'equipment': return `/org/${orgId}/equipment`;
      case 'knowledge-document':
      case 'manufacturer':
      case 'product': return `/org/${orgId}/knowledge`;
      default: return null;
    }
  }, [orgId, rel.targetId, rel.targetKind]);
  if (!to) return null;
  return <Link className="underline" to={to}>{label}</Link>;
}

/* ---------------------------------------------------------------------------
 * Analytics-surface presentation helpers (local to this page).
 * ------------------------------------------------------------------------- */

const tableHeadRow = 'text-[11px] font-semibold uppercase tracking-wide st-mute';
const tableHeadCell = 'sticky top-0 z-[1] whitespace-nowrap bg-[var(--surface-tint)] p-2 text-start';

const statAccent: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  craft: 'bg-[var(--craft)]',
  mute: 'bg-[var(--accent)]',
};

/** Pill segmented control with a sliding active indicator (RTL-safe). */
function SegmentedTabs<T extends string>({ ariaLabel, value, items, onChange }: {
  ariaLabel: string;
  value: T;
  items: { id: T; label: string }[];
  onChange: (next: T) => void;
}) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activeRef = useRef<HTMLButtonElement | null>(null);
  const [box, setBox] = useState({ start: 0, size: 0 });

  // Measured after every render so label/font-width changes keep the pill
  // aligned; state is guarded so re-measuring cannot loop.
  useLayoutEffect(() => {
    const measure = () => {
      const el = activeRef.current;
      if (!el) return;
      const start = el.offsetLeft;
      const size = el.offsetWidth;
      setBox((prev) => (prev.start === start && prev.size === size ? prev : { start, size }));
    };
    measure();
    window.addEventListener('resize', measure);
    return () => window.removeEventListener('resize', measure);
  });

  return (
    <div
      ref={trackRef}
      role="tablist"
      aria-label={ariaLabel}
      className="relative mb-4 flex gap-1 overflow-x-auto rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
      onKeyDown={(e) => {
        const index = items.findIndex((x) => x.id === value);
        if (index < 0) return;
        const rtl = document.dir === 'rtl';
        let next = -1;
        if (e.key === 'ArrowRight') next = (index + (rtl ? -1 : 1) + items.length) % items.length;
        else if (e.key === 'ArrowLeft') next = (index + (rtl ? 1 : -1) + items.length) % items.length;
        else if (e.key === 'Home') next = 0;
        else if (e.key === 'End') next = items.length - 1;
        if (next < 0) return;
        e.preventDefault();
        onChange(items[next].id);
        requestAnimationFrame(() => {
          trackRef.current?.querySelectorAll<HTMLButtonElement>('[role="tab"]')[next]?.focus();
        });
      }}
    >
      {box.size > 0 ? (
        <span
          aria-hidden
          className="pointer-events-none absolute top-1 bottom-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[left,width] duration-200 ease-[var(--ease-out)]"
          style={{ left: box.start, width: box.size }}
        />
      ) : null}
      {items.map((item) => {
        const active = item.id === value;
        return (
          <button
            key={item.id}
            ref={active ? activeRef : undefined}
            type="button"
            role="tab"
            aria-selected={active}
            tabIndex={active ? 0 : -1}
            onClick={() => onChange(item.id)}
            className={`relative z-10 min-h-[44px] shrink-0 whitespace-nowrap rounded-[var(--r-pill)] px-3.5 text-sm font-semibold transition-colors ${
              active ? 'text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'st-mute hover:text-[var(--ink)]'
            }`}
          >
            {item.label}
          </button>
        );
      })}
    </div>
  );
}
