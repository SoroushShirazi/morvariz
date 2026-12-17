// Batch87: quality center — product genealogy explorer, nonconformance
// workflow, versioned inspection templates, holds, metrics with stated
// definitions, and batch/equipment impact lookups. Read-only members see
// lists and genealogy; every mutation is server-permission-gated with
// errors rendered inline (blind 404s preserved).

import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { dateLocaleOf, tmLabel, useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import {
  Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select,
  Skeleton, StatusText, TableCaption, TextArea, TextInput, useMutation, type PillTone,
  ConfirmDialog,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import { CalendarRangeSelect } from '../components/ui/calendar-range-select';
import type { CalendarRange } from '../components/ui/calendar';
import { LearnLink } from '../components/LearnLink';
import { useApi } from '../components/useApi';
import { InspectionExecutionSection } from './QualityInspectionExecution';

interface Genealogy {
  caseId: string; caseNumber: string; status: string; clinicName: string; dentistName?: string | null;
  patientRef: string; revisionCount: number;
  lines: { lineId: string; tooth: string; shade: string; catalogName: string; material?: string | null; status: string }[];
  revisions: { number: number; reason: string; at: string }[];
  assets: { assetId: string; fileName: string; version: number; sha256: string; sizeBytes: number }[];
  measurements: { id: string; label: string; tooth?: string | null; distanceModelUnits: number; scaleIsMillimetres: boolean; at: string }[];
  handoffs: { handoffId: string; assetVersion: number; taskId?: string | null; status: string; sourceRevision?: number | null; at: string }[];
  tasks: { taskId: string; title: string; kind: string; status: string; sourceInspectionId?: string | null; operations: { operationId: string; type: string; status: string; equipmentId?: string | null; equipmentName?: string | null; operatorId?: string | null; startedAt?: string | null; completedAt?: string | null; outcome?: string | null }[] }[];
  movements: { movementId: string; itemSku: string; lot?: string | null; quantity: number; unit: string; type: string; taskId?: string | null; at: string }[];
  inspections: { inspectionId: string; verdict: string; reason?: string | null; templateId?: string | null; templateRevision?: number | null; at: string; observations: { observationId: string; item: string; observedValue: string; unit?: string | null; result?: string | null }[]; nonconformances: { ncrId: string; title: string; status: string; category: string; reworkTaskId?: string | null; hasInvestigation: boolean }[] }[];
  shipments: { shipmentId: string; shipmentNumber: string; status: string; createdAt: string }[];
  packages: { packageId: string; direction: string; assetVersion: number; sha256: string; at: string }[];
  holds: { holdId: string; scopeKind: string; reason: string; status: string; at: string }[];
  gaps: string[];
}

interface Ncr {
  ncrId: string; caseId: string; inspectionId: string; taskId?: string | null; operationId?: string | null;
  equipmentId?: string | null; materialMovementId?: string | null; category: string; title: string;
  description: string; evidenceAssetId?: string | null; reporterMembershipId: string; ownerMembershipId?: string | null;
  status: string; reworkTaskId?: string | null; resolutionNote?: string | null; createdAtUtc: string;
}

interface ActionRow {
  actionId: string; investigationId: string; title: string; responsibleMembershipId: string;
  dueDate?: string | null; status: string; evidenceAssetId?: string | null;
  completionNote?: string | null; verificationResult?: string | null;
  verifiedByMembershipId?: string | null; verifiedAtUtc?: string | null;
  effectivenessReviewId?: string | null; effectivenessResult?: string | null;
  effectivenessReviewedAtUtc?: string | null; createdAtUtc: string;
}

interface EffectivenessRow {
  reviewId: string; actionId: string; method: string; windowStart: string; windowEnd: string;
  result: string; evidenceAssetId?: string | null; note: string;
  reviewerMembershipId: string; reviewedAtUtc: string;
}

interface Template {
  templateId: string; title: string; category: string; stage?: string | null; status: string;
  currentRevisionId?: string | null; currentRevisionNumber?: number | null; revisionCount: number;
  supersedesTemplateId?: string | null; createdAtUtc: string;
}

interface TemplateRevision { revisionId: string; revisionNumber: number; title: string; items: { code?: string | null; text: string; requiresEvidence: boolean }[]; }

interface Hold {
  holdId: string; scopeKind: string; scopeId: string; scopeLabel: string; reason: string;
  status: string; createdAtUtc: string; releasedByMembershipId?: string | null; releasedAtUtc?: string | null; releaseNote?: string | null;
}

interface Metric {
  key: string; label: string; value: string; unit: string; basis: string; window: string;
  exclusions: string; labelCode?: string; unitCode?: string; basisCode?: string;
  windowCode?: string; exclusionsCode?: string; basisArgs?: string[] | null;
  counts?: { code: string; count: number }[] | null;
}

/** Minimal roster shape: names resolve membership ids in review/release records. */
interface MemberRow { membershipId: string; userName: string }

const NCR_NEXT: Record<string, string[]> = {
  Open: ['UnderInvestigation'],
  UnderInvestigation: ['ActionRequired'],
  ActionRequired: ['InRework'],
  InRework: ['AwaitingVerification'],
  AwaitingVerification: ['Resolved'],
  Resolved: ['Closed'],
  Closed: [],
};

/** Canonical NCR pipeline. The track reads the server-returned status code, so
 * it shows workflow position only — never invented timestamps or history. */
const NCR_STAGES = ['Open', 'UnderInvestigation', 'ActionRequired', 'InRework', 'AwaitingVerification', 'Resolved', 'Closed'] as const;

function ncrTone(status: string): PillTone {
  if (status === 'Resolved' || status === 'Closed') return 'ok';
  if (status === 'AwaitingVerification') return 'warn';
  if (status === 'InRework') return 'info';
  return 'craft';
}

/** Design handoffs carry their own label catalogue (`handoffStatus_*`) instead
 * of entries in the shared status map; an unknown code stays readable. */
function handoffStatusLabel(t: ReturnType<typeof useLang>['t'], status: string): string {
  return (t as unknown as Record<string, string>)[`handoffStatus_${status}`] ?? status;
}

/** Inspection verdict is a recorded Pass/Fail judgment, not a workflow state. */
function verdictLabel(t: ReturnType<typeof useLang>['t'], verdict: string): string {
  if (verdict === 'Pass') return t.verdictPass;
  if (verdict === 'Fail') return t.verdictFail;
  return verdict;
}

/** Template lifecycle matches the document lifecycle. The shared status map
 * predates `stSuperseded`/`stArchived`, so those two are named here and every
 * other code still resolves through `StatusText`. */
function TemplateStatus({ code }: { code: string }) {
  const { t } = useLang();
  const label = code === 'Superseded' ? t.stSuperseded : code === 'Archived' ? t.stArchived : null;
  return <>{label ?? <StatusText code={code} />}</>;
}

/** Compact horizontal stage meter for collapsed NCR cards. */
function NcrStageTrack({ status }: { status: string }) {
  const at = (NCR_STAGES as readonly string[]).indexOf(status);
  return (
    <span className="mt-1.5 flex items-center gap-1" role="img" aria-label={`${status} ${at >= 0 ? at + 1 : 0}/${NCR_STAGES.length}`}>
      {NCR_STAGES.map((stage, i) => (
        <span
          key={stage}
          aria-hidden
          className={`h-1.5 flex-1 rounded-[var(--r-pill)] ${at >= 0 && i <= at
            ? i === at ? 'bg-[var(--accent)]' : 'bg-[var(--accent)]/45'
            : 'bg-[var(--border)]'}`}
        />
      ))}
    </span>
  );
}

/** Vertical NCR timeline for the expanded record: completed / current / upcoming. */
function NcrTimeline({ status }: { status: string }) {
  const at = (NCR_STAGES as readonly string[]).indexOf(status);
  return (
    <ol className="mt-1.5">
      {NCR_STAGES.map((stage, i) => {
        const done = at >= 0 && i < at;
        const current = i === at;
        return (
          <li key={stage} className="flex gap-2">
            <span aria-hidden className="flex w-3 shrink-0 flex-col items-center">
              <span className={`mt-1.5 h-2.5 w-2.5 rounded-full ${current ? 'bg-[var(--accent)]' : done ? 'bg-[var(--ok)]' : 'bg-[var(--border-strong)]'}`} />
              {i < NCR_STAGES.length - 1 ? <span className={`w-px flex-1 ${done ? 'bg-[var(--ok)]/40' : 'bg-[var(--border)]'}`} /> : null}
            </span>
            <span className={`pb-2 text-xs ${current ? 'font-bold text-[var(--ink)]' : done ? 'st-mute' : 'st-faint'}`}>
              <StatusText code={stage} />
            </span>
          </li>
        );
      })}
    </ol>
  );
}

export function QualityCenterPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  // Q-12: membership ids in review/release records resolve to names from the
  // same roster other pages already read; the raw id stays available on hover.
  const roster = useApi<MemberRow[]>(orgId ? `/orgs/${orgId}/members` : null);
  const members = roster.data ?? [];
  const [params, setParams] = useSearchParams();
  const [tab, setTab] = useState<'genealogy' | 'ncrs' | 'templates' | 'holds' | 'metrics' | 'impact' | 'inspections' | 'execution' | 'release'>(
    (() => {
      const initial = params.get('tab');
      return (['genealogy', 'inspections', 'execution', 'ncrs', 'templates', 'holds', 'release', 'metrics', 'impact'] as string[]).includes(initial ?? '')
        ? (initial as 'genealogy' | 'ncrs' | 'templates' | 'holds' | 'metrics' | 'impact' | 'inspections' | 'execution' | 'release')
        : 'genealogy';
    })());
  useEffect(() => {
    const next = params.get('tab');
    if (next && (['genealogy', 'inspections', 'execution', 'ncrs', 'templates', 'holds', 'release', 'metrics', 'impact'] as string[]).includes(next)
      && next !== tab) setTab(next as typeof tab);
  }, [params, tab]);
  function chooseTab(next: typeof tab) {
    setTab(next);
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p, { replace: true });
  }
  return (
    <Page title={t.qualityCenter} eyebrow={t.qualityCenterEyebrow} description={t.qualityCenterHint} actions={<LearnLink orgId={orgId ?? ''} journey="quality" />}>
      <SegmentedTabs
        ariaLabel={t.qualityCenter}
        value={tab}
        onChange={chooseTab}
        items={(['genealogy', 'inspections', 'execution', 'ncrs', 'templates', 'holds', 'release', 'metrics', 'impact'] as const).map((k) => ({
          id: k,
          label: k === 'inspections' ? t.qr_tabInspections
            : k === 'execution' ? t.qi_tabExecution
              : k === 'release' ? t.qr_tabRelease
                : t[`qc_${k}` as keyof typeof t] as string,
        }))}
      />
      {tab === 'genealogy' ? <GenealogySection /> : null}
      {tab === 'inspections' ? <InspectionReviewSection members={members} /> : null}
      {tab === 'execution' ? <InspectionExecutionSection /> : null}
      {tab === 'release' ? <QualityReleaseSection members={members} /> : null}
      {tab === 'ncrs' ? <NcrSection /> : null}
      {tab === 'templates' ? <TemplateSection /> : null}
      {tab === 'holds' ? <HoldSection /> : null}
      {tab === 'metrics' ? <MetricsSection /> : null}
      {tab === 'impact' ? <ImpactSection /> : null}
    </Page>
  );
}

function GenealogySection() {
  const { t, lang } = useLang();
  const [caseId, setCaseId] = useState('');
  const [submitted, setSubmitted] = useState<string | null>(null);
  const detail = useApi<Genealogy>(submitted ? `/cases/${submitted}/genealogy` : null);
  return (
    <Section title={t.qc_genealogy} hint={t.qc_genealogyHint}>
      <form
        className="mb-3 flex flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row"
        onSubmit={(e) => { e.preventDefault(); if (caseId.trim()) setSubmitted(caseId.trim()); }}
      >
        <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} placeholder={t.qc_caseIdPh} dir="ltr" aria-label={t.qc_caseIdPh} className="tnum flex-1" />
        <SecondaryButton type="submit">{t.search}</SecondaryButton>
      </form>
      {!submitted ? <Empty title={t.qc_genealogy}>{t.qc_genealogyEmpty}</Empty> : detail.loading && !detail.data ? <Skeleton lines={4} /> : detail.error && !detail.data ? (
        detail.error instanceof ApiError && detail.error.problem.status === 403 ? (
          <Empty title={t.qc_genealogy}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={detail.error} onRetry={detail.refresh} />
        )
      ) : detail.data ? (
        <>
          <p className="tnum mb-2 text-xs st-faint">
            {detail.data.caseNumber} · <StatusText code={detail.data.status} /> · {detail.data.clinicName}
            {detail.data.dentistName ? ` · ${detail.data.dentistName}` : ''} · {t.qc_revisions}: {detail.data.revisionCount}
          </p>
          {detail.data.gaps.length > 0 ? (
            <ul className="mb-2 flex flex-col gap-1">
              {detail.data.gaps.map((g, i) => (
                <li key={i} className="tnum rounded-[var(--r-sm)] border border-dashed border-[var(--border)] px-2 py-1 text-xs st-faint">{t.qc_missing}: {g}</li>
              ))}
            </ul>
          ) : null}
          <GenealogyList title={t.qc_units} count={detail.data.lines.length} empty={t.qc_noUnits}>
            {detail.data.lines.map((l) => (
              <li key={l.lineId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                <span className="font-semibold">{l.tooth}</span> · {l.catalogName} · {l.shade}{l.material ? ` · ${l.material}` : ''} · <StatusText code={l.status} />
              </li>
            ))}
          </GenealogyList>
          <GenealogyList title={t.qc_handoffs} count={detail.data.handoffs.length} empty={t.qc_noHandoffs}>
            {detail.data.handoffs.map((h) => (
              <li key={h.handoffId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                v{h.assetVersion} · {handoffStatusLabel(t, h.status)}{h.sourceRevision != null ? ` · r${h.sourceRevision}` : ''} · {formatDateTime(h.at, lang)}
              </li>
            ))}
          </GenealogyList>
          <GenealogyList title={t.qc_operations} count={detail.data.tasks.reduce((n, x) => n + x.operations.length, 0)} empty={t.qc_noOperations}>
            {detail.data.tasks.flatMap((task) => task.operations.map((o) => (
              <li key={o.operationId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                <span className="font-semibold">{o.type}</span> · <StatusText code={o.status} />{o.equipmentName ? ` · ${o.equipmentName}` : ''}{o.outcome ? ` · ${o.outcome}` : ''}
                <span className="block text-xs st-faint">{task.title} · {task.kind} · <StatusText code={task.status} /></span>
              </li>
            )))}
          </GenealogyList>
          <GenealogyList title={t.qc_materialMoves} count={detail.data.movements.length} empty={t.qc_noMovements}>
            {detail.data.movements.map((m) => (
              <li key={m.movementId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                {m.type} · {m.quantity} {m.unit} · {m.itemSku}{m.lot ? ` · ${t.lot}: ${m.lot}` : ''}
              </li>
            ))}
          </GenealogyList>
          <GenealogyList title={t.qc_inspections} count={detail.data.inspections.length} empty={t.qc_noInspections}>
            {detail.data.inspections.map((i) => (
              <li key={i.inspectionId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                <p className="tnum"><span className="font-semibold">{verdictLabel(t, i.verdict)}</span>{i.reason ? ` · ${i.reason}` : ''}{i.templateId ? ` · ${t.qc_templateShort}: r${i.templateRevision}` : ''}</p>
                {i.observations.map((o) => (
                  <p key={o.observationId} className="tnum mt-0.5 st-faint">{o.item}: {o.observedValue}{o.unit ? ` ${o.unit}` : ''}{o.result ? ` (${o.result === 'Pass' ? verdictLabel(t, 'Pass') : o.result === 'Fail' ? verdictLabel(t, 'Fail') : o.result})` : ''}</p>
                ))}
                {i.nonconformances.map((n) => (
                  <p key={n.ncrId} className="tnum mt-0.5">{tmLabel(t, 'NCR')}: <span className="font-semibold">{n.title}</span> · <StatusText code={n.status} />{n.reworkTaskId ? ` · ${t.qc_reworkLinked}` : ''}</p>
                ))}
              </li>
            ))}
          </GenealogyList>
          <GenealogyList title={t.qc_shipments} count={detail.data.shipments.length} empty={t.qc_noShipments}>
            {detail.data.shipments.map((s) => (
              <li key={s.shipmentId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                {s.shipmentNumber} · <StatusText code={s.status} /> · {formatDateTime(s.createdAt, lang)}
              </li>
            ))}
          </GenealogyList>
          {detail.error ? <div className="mt-1.5"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
        </>
      ) : null}
    </Section>
  );
}

function GenealogyList({ title, count, empty, children }: { title: string; count: number; empty: string; children: React.ReactNode }) {
  return (
    <div className="mb-2">
      <h3 className="mb-1 text-sm font-semibold">{title} ({count})</h3>
      {count === 0 ? <p className="text-xs st-mute">{empty}</p> : <ul className="flex flex-col gap-1">{children}</ul>}
    </div>
  );
}

function NcrSection() {
  const { t } = useLang();
  const { orgId } = useParams();
  const openList = useApi<Ncr[]>(`/orgs/${orgId}/quality/ncrs/open`);
  const [selected, setSelected] = useState<Ncr | null>(null);
  return (
    <Section title={t.qc_ncrs} hint={openList.data ? `${openList.data.length}` : undefined}>
      {openList.loading && !openList.data ? <Skeleton lines={3} /> : openList.error && !openList.data ? <ErrorBox error={openList.error} onRetry={openList.refresh} /> : !openList.data || openList.data.length === 0 ? <Empty>{t.qc_noNcrs}</Empty> : (
        <ul className="mb-3 flex flex-col gap-1.5">
          {openList.data.map((n) => (
            <li key={n.ncrId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] text-sm shadow-[var(--shadow-1)]">
              <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[ncrTone(n.status)]}`} />
              <button type="button" onClick={() => setSelected(selected?.ncrId === n.ncrId ? null : n)} aria-expanded={selected?.ncrId === n.ncrId} className="min-w-0 w-full min-h-[44px] px-3 py-2 text-start ps-4">
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="tnum min-w-0 break-words font-semibold">{n.title}</span>
                  <span className="flex shrink-0 items-center gap-1.5">
                    <Pill tone={ncrTone(n.status)}><StatusText code={n.status} /></Pill>
                    <span aria-hidden className="grid h-5 w-5 place-items-center rounded-full bg-[var(--surface-tint)] text-[0.7rem] font-bold st-mute">
                      {selected?.ncrId === n.ncrId ? '−' : '+'}
                    </span>
                  </span>
                </span>
                <span className="tnum mt-0.5 block break-words text-xs st-faint">{n.category}</span>
                <NcrStageTrack status={n.status} />
              </button>
              {selected?.ncrId === n.ncrId ? <NcrDetail ncrId={n.ncrId} onChanged={openList.refresh} /> : null}
            </li>
          ))}
        </ul>
      )}
      <NcrCreate orgId={orgId ?? ''} onChanged={openList.refresh} />
    </Section>
  );
}

function NcrCreate({ orgId, onChanged }: { orgId: string; onChanged: () => void }) {
  const { t } = useLang();
  void orgId;
  const mutation = useMutation();
  const [caseId, setCaseId] = useState('');
  const [inspectionId, setInspectionId] = useState('');
  const [category, setCategory] = useState('');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const categories: [string, string][] = [
    ['Appearance', t.qc_catAppearance],
    ['Dimension', t.qc_catDimension],
    ['Material', t.qc_catMaterial],
    ['Process', t.qc_catProcess],
    ['Documentation', t.qc_catDocumentation],
    ['Other', t.qc_catOther],
  ];

  async function create(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy || !caseId.trim() || !inspectionId.trim() || !category || !title.trim() || !description.trim()) return;
    await mutation.run(
      () =>
        api(`/cases/${caseId.trim()}/ncrs`, {
          method: 'POST',
          body: JSON.stringify({
            inspectionId: inspectionId.trim(), category, title: title.trim(),
            description: description.trim(), evidenceAssetId: null, taskId: null, operationId: null,
            equipmentId: null, materialMovementId: null, opKey: null,
          }),
        }).then(() => { setCaseId(''); setInspectionId(''); setCategory(''); setTitle(''); setDescription(''); }),
      onChanged,
    );
  }

  return (
    <form onSubmit={create} className="grid gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 md:grid-cols-2">
      <p className="text-[0.62rem] font-semibold uppercase tracking-wide st-faint md:col-span-2">{t.qc_newNcr}</p>
      {mutation.error ? <div className="mb-1 md:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
      <Field label={t.qc_caseId}><TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} dir="ltr" className="tnum" maxLength={64} /></Field>
      <Field label={t.qc_inspectionId}><TextInput value={inspectionId} onChange={(e) => setInspectionId(e.target.value)} dir="ltr" className="tnum" maxLength={64} /></Field>
      <Field label={t.qc_ncrCategory}>
        <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.qc_ncrCategory}>
          <option value="">—</option>
          {categories.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
        </Select>
      </Field>
      <Field label={t.qc_title}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} required /></Field>
      <Field label={t.qc_description}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={2000} required /></Field>
      <div className="md:col-span-2"><SecondaryButton type="submit" disabled={mutation.busy || !category}>{t.qc_createNcr}</SecondaryButton></div>
    </form>
  );
}

function NcrDetail({ ncrId, onChanged }: { ncrId: string; onChanged: () => void }) {
  const { t } = useLang();
  const detail = useApi<Ncr>(`/quality/ncrs/${ncrId}`);
  const inv = useApi<{ investigationId: string; status: string; findings?: string | null; cause?: string | null; causeStatus: string; ownerMembershipId: string; reviewerMembershipId?: string | null } | null>(`/quality/ncrs/${ncrId}/investigation`);
  const acts = useApi<ActionRow[]>(inv.data
    ? `/quality/investigations/${inv.data.investigationId}/actions` : null);
  const mutation = useMutation();
  const [reworkId, setReworkId] = useState('');
  const [note, setNote] = useState('');

  async function act(path: string, body?: unknown) {
    await mutation.run(() => api(path, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), () => { detail.refresh(); inv.refresh(); acts.refresh(); onChanged(); });
  }

  const n = detail.data;
  const nexts = n ? NCR_NEXT[n.status] ?? [] : [];
  return (
    <div className="border-t border-[var(--border)] bg-[var(--surface)] px-3 pb-3 pt-2.5 ps-4">
      {detail.loading && !n ? <Skeleton lines={2} /> : detail.error && !n ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : n ? (
        <>
          {mutation.error ? <div className="mb-1.5"><ErrorBox error={mutation.error} /></div> : null}
          <div className="mt-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
            <p className="text-[0.6rem] font-semibold uppercase tracking-wide st-faint">{n.category}</p>
            <p className="mt-0.5 st-mute">{n.description}</p>
            <NcrTimeline status={n.status} />
            {n.reworkTaskId ? <p className="text-[0.62rem] font-semibold text-[var(--info)]">{t.qc_reworkLinked}</p> : null}
            {n.resolutionNote ? <p className="mt-0.5 text-[0.62rem] st-mute">{n.resolutionNote}</p> : null}
          </div>
          {nexts.length > 0 ? (
            <span className="mt-2 flex flex-wrap gap-1.5">
              {nexts.map((to) => (
                <Button
                  key={to}
                  type="button"
                  variant={to === 'Resolved' ? 'default' : 'secondary'}
                  className="!min-h-[44px] !px-3 !text-xs"
                  onClick={() => void act(`/quality/ncrs/${ncrId}/transitions`, { toStatus: to, ownerId: null, resolutionNote: to === 'Resolved' ? note.trim() : null })}
                  disabled={to === 'Resolved' && note.trim().length < 3}
                >
                  <span aria-hidden className="inline-block rtl:rotate-180">→</span> {to}
                </Button>
              ))}
            </span>
          ) : null}
          {n.status === 'ActionRequired' && !n.reworkTaskId ? (
            <form
              className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
              onSubmit={(e) => { e.preventDefault(); if (reworkId.trim()) void act(`/quality/ncrs/${ncrId}/rework-link`, { reworkTaskId: reworkId.trim() }).then(() => setReworkId('')); }}
            >
              <TextInput value={reworkId} onChange={(e) => setReworkId(e.target.value)} placeholder={t.qc_reworkIdPh} dir="ltr" aria-label={t.qc_reworkIdPh} className="tnum flex-1 !min-h-[44px] !py-1 text-xs" />
              <SecondaryButton type="submit" disabled={!reworkId.trim()}>{t.qc_linkRework}</SecondaryButton>
            </form>
          ) : null}
          {n.status === 'AwaitingVerification' ? (
            <form
              className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
              onSubmit={(e) => { e.preventDefault(); void act(`/quality/ncrs/${ncrId}/transitions`, { toStatus: 'Resolved', ownerId: null, resolutionNote: note.trim() || undefined }); }}
            >
              <TextInput value={note} onChange={(e) => setNote(e.target.value)} placeholder={t.qc_resolutionNotePh} maxLength={1000} aria-label={t.qc_resolutionNotePh} className="flex-1 !min-h-[44px] !py-1 text-xs" />
              <SecondaryButton type="submit">{t.qc_resolve}</SecondaryButton>
            </form>
          ) : null}
          <div className="mt-2.5 border-t border-[var(--border)] pt-2">
            <p className="mb-1 text-[0.6rem] font-semibold uppercase tracking-wide st-faint">
              {t.qc_investigation}{inv.data ? <span className="tnum font-semibold normal-case"> · <StatusText code={inv.data.status} /></span> : null}
            </p>
            {inv.loading && !inv.data ? <Skeleton lines={1} /> : inv.error && !inv.data ? <ErrorBox error={inv.error} onRetry={inv.refresh} /> : !inv.data ? (
              <SecondaryButton type="button" className="!min-h-[44px] !py-1 text-xs" onClick={() => void act(`/quality/ncrs/${ncrId}/investigation`, {})}>{t.qc_startInvestigation}</SecondaryButton>
            ) : (
              <p className="tnum text-xs st-faint">
                {inv.data.findings ?? t.qc_noFindings}{inv.data.cause ? ` · ${t.qc_cause}: ${inv.data.cause} (${inv.data.causeStatus})` : ''}
              </p>
            )}
            {inv.error ? <div className="mt-1"><ErrorBox error={inv.error} onRetry={inv.refresh} /></div> : null}
          </div>
          {inv.data ? (
            <div className="mt-2.5 border-t border-[var(--border)] pt-2">
              <p className="mb-1 text-[0.6rem] font-semibold uppercase tracking-wide st-faint">
                {t.ca_actions}{acts.data ? <span className="tnum font-semibold normal-case"> · {acts.data.length}</span> : null}
              </p>
              {acts.loading && !acts.data ? <Skeleton lines={2} /> : acts.error && !acts.data ? (
                <ErrorBox error={acts.error} onRetry={acts.refresh} />
              ) : !acts.data || acts.data.length === 0 ? (
                <p className="text-xs st-mute">{t.ca_noActions}</p>
              ) : (
                <ul className="flex flex-col gap-1.5">
                  {acts.data.map((a) => (
                    <li key={a.actionId}>
                      <NcrActionCard action={a} onChanged={() => {
                        acts.refresh();
                        inv.refresh();
                        detail.refresh();
                        onChanged();
                      }} />
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}
        </>
      ) : null}
    </div>
  );
}

function effectivenessTone(result?: string | null): 'ok' | 'warn' | 'err' | 'mute' {
  if (result === 'Effective') return 'ok';
  if (result === 'PartiallyEffective' || result === 'Inconclusive') return 'warn';
  if (result === 'Ineffective') return 'err';
  return 'mute';
}

function effectivenessLabel(t: ReturnType<typeof useLang>['t'], result?: string | null): string {
  if (result === 'Effective') return t.ca_effective;
  if (result === 'PartiallyEffective') return t.ca_partially;
  if (result === 'Ineffective') return t.ca_ineffective;
  if (result === 'Inconclusive') return t.ca_inconclusive;
  return t.ca_unreviewed;
}

function NcrActionCard({ action, onChanged }: { action: ActionRow; onChanged: () => void }) {
  const { t } = useLang();
  const history = useApi<EffectivenessRow[]>(`/quality/actions/${action.actionId}/effectiveness`);
  const mutation = useMutation();
  const [completionNote, setCompletionNote] = useState('');
  const [verification, setVerification] = useState('');
  const [method, setMethod] = useState('');
  const [windowRange, setWindowRange] = useState<CalendarRange>({});
  const [result, setResult] = useState('Effective');
  const [effectivenessNote, setEffectivenessNote] = useState('');
  const [evidenceId, setEvidenceId] = useState('');
  const windowStart = isoDay(windowRange.from);
  const windowEnd = isoDay(windowRange.to);

  async function act(path: string, body?: unknown) {
    await mutation.run(
      () => api(`/quality/actions/${action.actionId}/${path}`, {
        method: 'POST',
        body: body === undefined ? undefined : JSON.stringify(body),
      }),
      () => {
        history.refresh();
        setCompletionNote('');
        setVerification('');
        setMethod('');
        setWindowRange({});
        setEffectivenessNote('');
        setEvidenceId('');
        onChanged();
      },
    );
  }

  const canClose = action.status === 'Verified' && action.effectivenessResult === 'Effective';
  const actionEdge = action.status === 'Closed' || action.status === 'Verified'
    ? 'border-s-[var(--ok)]'
    : action.status === 'Completed' ? 'border-s-[var(--info)]' : 'border-s-[var(--warn)]';
  return (
    <div className={`rounded-[var(--r-sm)] border border-[var(--border)] border-s-[3px] ${actionEdge} bg-[var(--surface)] px-2.5 py-2 text-xs`}>
      <div className="flex flex-wrap items-start justify-between gap-1.5">
        <span className="font-semibold">{action.title}</span>
        <span className="flex flex-wrap gap-1.5">
          <Pill tone={action.status === 'Closed' ? 'ok' : action.status === 'Verified' ? 'ok' : 'mute'}><StatusText code={action.status} /></Pill>
          <Pill tone={effectivenessTone(action.effectivenessResult)}>
            {effectivenessLabel(t, action.effectivenessResult)}
          </Pill>
        </span>
      </div>
      <p className="mt-0.5 st-faint">
        {t.ca_responsible}: {action.responsibleMembershipId.slice(0, 8)}
        {action.dueDate ? ` · ${t.ca_due}: ${action.dueDate}` : ''}
      </p>
      {action.completionNote ? <p className="mt-0.5 st-faint">{action.completionNote}</p> : null}
      {action.verificationResult ? <p className="mt-0.5 st-faint">{action.verificationResult}</p> : null}
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}

      {action.status === 'Open' ? (
        <form className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
          onSubmit={(e) => {
            e.preventDefault();
            if (completionNote.trim()) void act('complete', { note: completionNote.trim(), evidenceAssetId: null });
          }}>
          <TextInput value={completionNote} onChange={(e) => setCompletionNote(e.target.value)}
            placeholder={t.ca_completionNote} aria-label={t.ca_completionNote} maxLength={1000}
            className="flex-1 !min-h-[44px] !py-1 text-xs" />
          <SecondaryButton type="submit" disabled={mutation.busy || completionNote.trim().length < 3}>{t.ca_complete}</SecondaryButton>
        </form>
      ) : null}

      {action.status === 'Completed' ? (
        <form className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
          onSubmit={(e) => {
            e.preventDefault();
            if (verification.trim().length >= 3) void act('verify', { result: verification.trim() });
          }}>
          <TextInput value={verification} onChange={(e) => setVerification(e.target.value)}
            placeholder={t.ca_verificationResult} aria-label={t.ca_verificationResult} maxLength={1000}
            className="flex-1 !min-h-[44px] !py-1 text-xs" />
          <SecondaryButton type="submit" disabled={mutation.busy || verification.trim().length < 3}>{t.ca_verify}</SecondaryButton>
        </form>
      ) : null}

      {action.status === 'Verified' ? (
        <div className="mt-1.5 flex flex-col gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
          <div className="flex flex-wrap items-center justify-between gap-1.5">
            <span className="font-semibold">{t.ca_effectiveness}</span>
            <SecondaryButton type="button" disabled={mutation.busy || !canClose}
              title={canClose ? undefined : t.ca_closeRequiresEffective}
              onClick={() => void act('close')}>
              {t.ca_close}
            </SecondaryButton>
            {!canClose ? <span className="text-[0.65rem] st-faint">{t.ca_closeRequiresEffective}</span> : null}
          </div>
          <form className="grid gap-1.5 md:grid-cols-2"
            onSubmit={(e) => {
              e.preventDefault();
              if (!method.trim() || !windowStart || !windowEnd || effectivenessNote.trim().length < 3) return;
              void act('effectiveness', {
                method: method.trim(), windowStart, windowEnd, result,
                evidenceAssetId: evidenceId.trim() || null, note: effectivenessNote.trim(),
              });
            }}>
            <Field label={t.ca_method}>
              <TextInput value={method} onChange={(e) => setMethod(e.target.value)} maxLength={1000} />
            </Field>
            <Field label={t.ca_result}>
              <Select value={result} onChange={(e) => setResult(e.target.value)}>
                <option value="Effective">{t.ca_effective}</option>
                <option value="PartiallyEffective">{t.ca_partially}</option>
                <option value="Ineffective">{t.ca_ineffective}</option>
                <option value="Inconclusive">{t.ca_inconclusive}</option>
              </Select>
            </Field>
            <div className="md:col-span-2">
              <span className="mb-1.5 block text-[0.8125rem] font-semibold">{t.ca_windowStart} – {t.ca_windowEnd}</span>
              <CalendarRangeSelect
                value={windowRange}
                onChange={setWindowRange}
                label={`${t.ca_windowStart} – ${t.ca_windowEnd}`}
              />
            </div>
            <Field label={t.ca_note}>
              <TextInput value={effectivenessNote} onChange={(e) => setEffectivenessNote(e.target.value)} maxLength={2000} />
            </Field>
            <Field label={t.ca_evidence}>
              <TextInput value={evidenceId} onChange={(e) => setEvidenceId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
            </Field>
            <div className="md:col-span-2">
              <SecondaryButton type="submit"
                disabled={mutation.busy || !method.trim() || !windowStart || !windowEnd || effectivenessNote.trim().length < 3}>
                {t.ca_submit}
              </SecondaryButton>
            </div>
          </form>
        </div>
      ) : null}

      {history.data && history.data.length > 0 ? (
        <div className="mt-1.5">
          <p className="font-semibold">{t.ca_history}</p>
          <ul className="mt-0.5 flex flex-col gap-0.5">
            {history.data.map((h) => (
              <li key={h.reviewId} className="st-faint">
                <Pill tone={effectivenessTone(h.result)}>{effectivenessLabel(t, h.result)}</Pill>{' '}
                {h.windowStart} <span aria-hidden className="inline-block rtl:rotate-180">→</span> {h.windowEnd} · {h.method} · {h.note}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}

function TemplateSection() {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<Template[]>(`/orgs/${orgId}/quality/templates`);
  const mutation = useMutation();
  const [title, setTitle] = useState('');
  const [selected, setSelected] = useState<Template | null>(null);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!title.trim()) return;
    await mutation.run(
      () =>
        api<Template>(`/orgs/${orgId}/quality/templates`, {
          method: 'POST',
          body: JSON.stringify({ title: title.trim(), category: 'General', stage: null }),
        }).then((created) => { setTitle(''); setSelected(created); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.qc_templates} hint={list.data ? `${list.data.length}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.qc_noTemplates}</Empty> : (
        <ul className="mb-3 flex flex-col gap-1.5">
          {list.data.map((d) => (
            <li key={d.templateId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
              <button type="button" onClick={() => setSelected(selected?.templateId === d.templateId ? null : d)} aria-expanded={selected?.templateId === d.templateId} className="min-w-0 flex-1 min-h-[44px] text-start">
                <span className="tnum block break-words font-semibold">{d.title}</span>
                <span className="tnum block break-words text-xs st-faint">
                  {d.category} · <TemplateStatus code={d.status} />{d.currentRevisionNumber != null ? ` · r${d.currentRevisionNumber}` : ` · ${t.qc_noRevision}`}
                </span>
              </button>
              {selected?.templateId === d.templateId ? <TemplateDetail templateId={d.templateId} status={d.status} onChanged={list.refresh} /> : null}
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={create} className="grid gap-1.5 md:grid-cols-2">
        <Field label={t.qc_templateTitle}>
          <TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} required />
        </Field>
        <div className="flex items-end"><SecondaryButton type="submit" disabled={!title.trim()}>{t.qc_addTemplate}</SecondaryButton></div>
      </form>
    </Section>
  );
}

function TemplateDetail({ templateId, status, onChanged }: { templateId: string; status: string; onChanged: () => void }) {
  const { t } = useLang();
  const detail = useApi<TemplateRevision[]>(`/quality/templates/${templateId}/revisions`);
  const mutation = useMutation();
  const [itemsJson, setItemsJson] = useState('[{"text": "", "requiresEvidence": false}]');
  const [supersedeId, setSupersedeId] = useState('');

  function refresh() { detail.refresh(); onChanged(); }
  async function act(path: string, body?: unknown) {
    await mutation.run(() => api(path, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), refresh);
  }

  // Q-09: only the transitions the server accepts for the current status are
  // offered (Draft: submit; InReview: approve/changes; Approved: release;
  // Released: archive/supersede). The server stays authoritative.
  const actions: { path: string; label: string }[] = [];
  if (status === 'Draft') actions.push({ path: 'submit', label: t.qc_submit });
  if (status === 'InReview') {
    actions.push({ path: 'approve', label: t.qc_approve });
    actions.push({ path: 'request-changes', label: t.qc_requestChanges });
  }
  if (status === 'Approved') actions.push({ path: 'release', label: t.qc_release });
  if (status === 'Released') actions.push({ path: 'archive', label: t.qc_archive });
  const conflict = mutation.error instanceof ApiError && mutation.error.problem.status === 409;

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      {mutation.error ? <div className="mb-1.5"><ErrorBox error={mutation.error} /></div> : null}
      {conflict ? <p className="mb-1.5 text-xs st-mute">{t.qc_templateConflict}</p> : null}
      {detail.loading && !detail.data ? <Skeleton lines={2} /> : detail.error && !detail.data ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : (
        <ul className="mb-2 flex flex-col gap-1">
          {(detail.data ?? []).map((r) => (
            <li key={r.revisionId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
              <span className="font-semibold">r{r.revisionNumber}</span> · {r.title} · {r.items.length} {t.qc_items}
              {r.items.filter((i) => i.requiresEvidence).length > 0 ? ` · ${t.qc_evidenceRequired}` : ''}
            </li>
          ))}
        </ul>
      )}
      <div className="flex flex-wrap gap-1.5">
        {actions.map((a) => (
          <SecondaryButton key={a.path} type="button" className="!min-h-[44px] !py-1 text-xs" onClick={() => void act(`/quality/templates/${templateId}/${a.path}`)}>{a.label}</SecondaryButton>
        ))}
      </div>
      {status === 'Released' ? (
        <p className="mt-1 text-[0.65rem] st-faint">{t.qc_supersedeHint}</p>
      ) : null}
      <form
        className="mt-1.5 flex flex-col gap-1.5"
        onSubmit={(e) => {
          e.preventDefault();
          void mutation.run(
            () => api(`/quality/templates/${templateId}/revisions`, { method: 'POST', body: JSON.stringify({ title: null, itemsJson }) }),
            refresh,
          );
        }}
      >
        <textarea
          value={itemsJson}
          onChange={(e) => setItemsJson(e.target.value)}
          rows={3}
          dir="ltr"
          aria-label={t.qc_itemsJsonPh}
          className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 font-mono text-[11px]"
        />
        <div><SecondaryButton type="submit">{t.qc_addRevision}</SecondaryButton></div>
      </form>
      {status === 'Released' ? (
        <form
          className="mt-1.5 flex flex-col gap-1.5 sm:flex-row"
          onSubmit={(e) => { e.preventDefault(); if (supersedeId.trim()) void act(`/quality/templates/${templateId}/supersede`, { supersedingTemplateId: supersedeId.trim() }); }}
        >
          <TextInput value={supersedeId} onChange={(e) => setSupersedeId(e.target.value)} placeholder={t.qc_supersedingPh} dir="ltr" aria-label={t.qc_supersedingPh} className="tnum flex-1 !min-h-[44px] !py-1 text-xs" />
          <SecondaryButton type="submit" disabled={!supersedeId.trim()}>{t.qc_supersede}</SecondaryButton>
        </form>
      ) : null}
      {detail.error ? <div className="mt-1.5"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div> : null}
    </div>
  );
}

function HoldSection() {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<Hold[]>(`/orgs/${orgId}/quality/holds`);
  const mutation = useMutation();
  const [kind, setKind] = useState('Case');
  const [scopeId, setScopeId] = useState('');
  const [reason, setReason] = useState('');
  const [releaseNotes, setReleaseNotes] = useState<Record<string, string>>({});

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!scopeId.trim() || !reason.trim()) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/quality/holds`, {
          method: 'POST',
          body: JSON.stringify({ scopeKind: kind, scopeId: scopeId.trim(), reason: reason.trim() }),
        }).then(() => { setScopeId(''); setReason(''); }),
      list.refresh,
    );
  }

  async function release(hold: Hold) {
    const note = (releaseNotes[hold.holdId] ?? '').trim();
    if (note.length < 3) return;
    const ok = await mutation.run(
      () => api(`/quality/holds/${hold.holdId}/release`, {
        method: 'POST',
        body: JSON.stringify({ releaseNote: note }),
      }),
      list.refresh,
    );
    if (ok) setReleaseNotes((prev) => ({ ...prev, [hold.holdId]: '' }));
  }

  return (
    <Section title={t.qc_holds} hint={t.qc_holdsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.qc_noHolds}</Empty> : (
        <ul className="mb-3 flex flex-col gap-1.5">
          {list.data.map((h) => {
            const releaseNote = releaseNotes[h.holdId] ?? '';
            return (
              <li key={h.holdId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                <span className="tnum block break-words font-semibold">{tmLabel(t, h.scopeKind)}: {h.scopeLabel}</span>
                <span className="tnum block break-words text-xs st-faint"><StatusText code={h.status} /> · {h.reason}</span>
                {h.status === 'Active' ? (
                  <div className="mt-1.5 flex flex-col gap-1.5">
                    <Field label={t.ecReleaseNote}>
                      <TextInput
                        value={releaseNote}
                        onChange={(e) => setReleaseNotes((prev) => ({ ...prev, [h.holdId]: e.target.value }))}
                        aria-label={t.ecReleaseNote}
                        maxLength={500}
                        className="!min-h-[44px] !py-1 text-xs"
                      />
                    </Field>
                    <span className="flex flex-wrap items-center gap-1.5">
                      <SecondaryButton
                        type="button"
                        className="!min-h-[44px] !py-1 text-xs"
                        disabled={mutation.busy || releaseNote.trim().length < 3}
                        title={releaseNote.trim().length < 3 ? t.errCheckFields : undefined}
                        onClick={() => void release(h)}
                      >
                        {t.qc_releaseHold}
                      </SecondaryButton>
                      {releaseNote.length > 0 && releaseNote.trim().length < 3 ? <span className="text-[0.65rem] st-faint">{t.errCheckFields}</span> : null}
                    </span>
                  </div>
                ) : null}
              </li>
            );
          })}
        </ul>
      )}
      <form onSubmit={create} className="grid gap-1.5 md:grid-cols-4">
        <Field label={t.qc_scopeKind}>
          <Select value={kind} onChange={(e) => setKind(e.target.value)} aria-label={t.qc_scopeKind}>
            {['Case', 'Task', 'Asset', 'Shipment'].map((k) => <option key={k} value={k}>{tmLabel(t, k)}</option>)}
          </Select>
        </Field>
        <Field label={t.qc_scopeId}>
          <TextInput value={scopeId} onChange={(e) => setScopeId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <Field label={t.qc_reason}>
          <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} />
        </Field>
        <div className="flex items-end"><SecondaryButton type="submit" disabled={!scopeId.trim() || !reason.trim()}>{t.qc_placeHold}</SecondaryButton></div>
      </form>
    </Section>
  );
}

function MetricsSection() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [days, setDays] = useState('30');
  const [submitted, setSubmitted] = useState('30');
  const list = useApi<Metric[]>(`/orgs/${orgId}/quality/metrics?days=${submitted}`);
  return (
    <Section title={t.qc_metrics} hint={t.qc_metricsHint}>
      <form
        className="mb-3 flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 sm:flex-row sm:items-end"
        onSubmit={(e) => { e.preventDefault(); const n = Math.trunc(Number(days)); setSubmitted(String(Number.isFinite(n) ? Math.min(365, Math.max(1, n)) : 30)); }}
      >
        <label className="flex min-w-0 flex-1 flex-wrap items-center gap-2">
          <span className="shrink-0 text-xs font-semibold st-mute">{t.qc_windowDays}</span>
          <TextInput value={days} onChange={(e) => setDays(e.target.value)} inputMode="numeric" dir="ltr" aria-label={t.qc_windowDays} className="tnum w-24 !min-h-[44px] !py-1" />
        </label>
        <SecondaryButton type="submit" className="!min-h-[44px] shrink-0">{t.search}</SecondaryButton>
      </form>
      {list.loading && !list.data ? <Skeleton lines={4} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data ? <Empty>{t.qc_noMetrics}</Empty> : (
        <ul className="grid gap-2 md:grid-cols-2 xl:grid-cols-3">
          {list.data.map((m) => (
            <li key={m.key}>
              <MetricCard metric={m} days={Number(submitted)} />
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

/** Tone accent for one quality metric, derived from its stable server key. */
function metricTone(key: string): PillTone {
  if (key.startsWith('inspections.pass')) return 'ok';
  if (key === 'inspections.fail' || key === 'actions.overdue') return 'err';
  if (key.startsWith('ncr.') || key.startsWith('rework') || key.startsWith('observations')
    || key === 'inspections.fail-rate' || key === 'holds.active') return 'warn';
  return 'info';
}

/** Stable quality status codes → localized labels. Unknown codes fall back to
 *  the shared status dictionary and only then to the raw code. */
function qualityStatusLabel(t: ReturnType<typeof useLang>['t'], code: string): string {
  const dict = t as unknown as Record<string, string>;
  if (code === 'Pass') return t.qi_pass;
  if (code === 'Fail') return t.qi_fail;
  if (code === 'Missing') return t.qi_missing;
  if (code === 'Invalid') return t.qi_invalid;
  if (code === 'Skipped') return t.qi_skipped;
  if (code === 'Approved') return t.qr_approved;
  if (code === 'Rejected') return t.qr_rejected;
  if (code === 'ChangesRequested') return t.qr_changes;
  if (code === 'PendingReview') return t.qr_pending;
  if (code === 'Effective') return t.ca_effective;
  if (code === 'PartiallyEffective') return t.ca_partially;
  if (code === 'Ineffective') return t.ca_ineffective;
  if (code === 'Inconclusive') return t.ca_inconclusive;
  const map: Record<string, string> = {
    Accepted: t.qr_st_accepted,
    Open: t.qr_st_open,
    InProgress: t.qr_st_in_progress,
    Blocked: t.qr_st_blocked,
    Completed: t.qr_st_completed,
    Cancelled: t.qr_st_cancelled,
    Verified: t.qr_st_verified,
    Closed: t.qr_st_closed,
    UnderInvestigation: t.qr_ncr_under_investigation,
    ActionRequired: t.qr_ncr_action_required,
    InRework: t.qr_ncr_in_rework,
    AwaitingVerification: t.qr_ncr_awaiting_verification,
    Resolved: t.qr_ncr_resolved,
  };
  return map[code] ?? dict[`st${code}`] ?? code;
}

function fillTemplate(template: string, values: string[]): string {
  return template.replace(/\{(\d+)\}/g, (_, i: string) => values[Number(i)] ?? '');
}

function chunk(values: string[], size: number): string[][] {
  const rows: string[][] = [];
  for (let i = 0; i + size <= values.length; i += size) rows.push(values.slice(i, i + size));
  return rows;
}

function metricLabel(t: ReturnType<typeof useLang>['t'], metric: Metric): string {
  const dict = t as unknown as Record<string, string>;
  const code = metric.labelCode ?? '';
  return dict[`qm_label_${code.replaceAll('-', '_')}`] ?? metric.label;
}

function metricUnit(t: ReturnType<typeof useLang>['t'], metric: Metric): string {
  const dict = t as unknown as Record<string, string>;
  return dict[`qm_unit_${metric.unitCode ?? metric.unit}`] ?? metric.unit;
}

function metricBasis(t: ReturnType<typeof useLang>['t'], metric: Metric): string {
  const dict = t as unknown as Record<string, string>;
  const template = dict[`qm_basis_${(metric.basisCode ?? '').replaceAll('-', '_')}`];
  return template ? fillTemplate(template, metric.basisArgs ?? []) : metric.basis;
}

function metricWindow(
  t: ReturnType<typeof useLang>['t'], metric: Metric, days: number, lang: ReturnType<typeof useLang>['lang'],
): string {
  const dict = t as unknown as Record<string, string>;
  const template = dict[`qm_window_${(metric.windowCode ?? '').replaceAll('-', '_')}`];
  return template ? fillTemplate(template, [formatCount(days, lang)]) : metric.window;
}

function metricExclusions(t: ReturnType<typeof useLang>['t'], metric: Metric): string {
  const dict = t as unknown as Record<string, string>;
  const code = metric.exclusionsCode ?? '';
  return dict[`qm_excl_${code.replaceAll('-', '_')}`] ?? metric.exclusions;
}

/** Counts keep locale grouping; the fail rate keeps its one-decimal reading and
 *  is rendered with the locale percent formatter rather than a raw token. */
function metricValue(
  t: ReturnType<typeof useLang>['t'], metric: Metric, lang: ReturnType<typeof useLang>['lang'],
): string {
  if (metric.key === 'inspections.fail-rate') {
    if (metric.value === 'n/a') return t.qm_not_available;
    const pct = Number.parseFloat(metric.value);
    return Number.isFinite(pct)
      ? new Intl.NumberFormat(dateLocaleOf(lang), {
        style: 'percent', minimumFractionDigits: 1, maximumFractionDigits: 1,
      }).format(pct / 100)
      : metric.value;
  }
  const count = Number(metric.value);
  return metric.value !== '' && Number.isFinite(count) && String(count) === metric.value
    ? formatCount(count, lang)
    : metric.value;
}

function MetricCard({ metric, days }: { metric: Metric; days: number }) {
  const { t, lang } = useLang();
  const tone = metricTone(metric.key);
  const counts = metric.counts ?? [];
  const value = metric.key === 'ncr.open.by-status' && counts.length > 0
    ? counts.map((c) => `${qualityStatusLabel(t, c.code)}: ${formatCount(c.count, lang)}`).join(' · ')
    : metricValue(t, metric, lang);
  const long = value.length > 22;
  const unit = metricUnit(t, metric);
  return (
    <div className="relative h-full overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[tone]}`} />
      <p className="ps-2 text-[11px] font-semibold st-mute">{metricLabel(t, metric)}</p>
      <p className={`tnum ps-2 mt-1 break-words font-bold ${long ? 'text-sm leading-snug' : 'text-2xl leading-tight'}`}>
        {value}
        {unit && metric.unitCode !== 'counts' ? <span className="ms-1 text-xs font-semibold st-faint">{unit}</span> : null}
      </p>
      <p className="ps-2 mt-1.5 text-[11px] st-faint">{metricBasis(t, metric)}</p>
      <p className="ps-2 mt-0.5 text-[10px] st-faint">
        {metricWindow(t, metric, days, lang)} · {metricExclusions(t, metric)}
      </p>
    </div>
  );
}

function ImpactSection() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [itemId, setItemId] = useState('');
  const [lot, setLot] = useState('');
  const [submittedLot, setSubmittedLot] = useState<{ itemId: string; lot: string } | null>(null);
  const lotResult = useApi<{ itemLabel: string; movements: { movementId: string; type: string; quantity: number; unit: string; caseId?: string | null; caseNumber?: string | null; taskId?: string | null; at: string }[]; caseNumbers: string[]; inspectionIds: string[]; ncrIds: string[]; shipmentNumbers: string[]; notes: string[] }>(
    submittedLot ? `/orgs/${orgId}/quality/impact/lot?${new URLSearchParams({ itemId: submittedLot.itemId, lot: submittedLot.lot }).toString()}` : null,
  );
  const [equipmentId, setEquipmentId] = useState('');
  const [submittedEq, setSubmittedEq] = useState<string | null>(null);
  const eqResult = useApi<{ equipmentLabel: string; operations: { operationId: string; type: string; status: string; taskId?: string | null; caseId?: string | null; caseNumber?: string | null; at: string }[]; notes: string[] }>(
    submittedEq ? `/orgs/${orgId}/quality/impact/equipment?${new URLSearchParams({ equipmentId: submittedEq }).toString()}` : null,
  );
  return (
    <Section title={t.qc_impact} hint={t.qc_impactHint}>
      <div className="grid gap-3 md:grid-cols-2">
        <form
          className="grid gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] p-2.5"
          onSubmit={(e) => { e.preventDefault(); if (itemId.trim() && lot.trim()) setSubmittedLot({ itemId: itemId.trim(), lot: lot.trim() }); }}
        >
          <p className="text-xs font-semibold">{t.qc_lotImpact}</p>
          <Field label={t.qc_itemId}><TextInput value={itemId} onChange={(e) => setItemId(e.target.value)} dir="ltr" className="tnum" maxLength={64} /></Field>
          <Field label={t.lot}><TextInput value={lot} onChange={(e) => setLot(e.target.value)} dir="ltr" className="tnum" maxLength={50} /></Field>
          <div className="flex flex-wrap gap-1.5">
            <SecondaryButton type="submit">{t.search}</SecondaryButton>
            {submittedLot ? <SecondaryButton type="button" onClick={() => { setSubmittedLot(null); setItemId(''); setLot(''); }}>{t.clearFilters}</SecondaryButton> : null}
          </div>
          {submittedLot ? (
            lotResult.loading && !lotResult.data ? <Skeleton lines={2} /> : lotResult.error ? <ErrorBox error={lotResult.error} onRetry={lotResult.refresh} /> : lotResult.data ? (
              <>
                <p className="tnum text-xs font-semibold">{lotResult.data.itemLabel} · {submittedLot.lot} ({lotResult.data.movements.length})</p>
                <ul className="flex max-h-48 flex-col gap-1 overflow-auto">
                  {lotResult.data.movements.map((m) => (
                    <li key={m.movementId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                      <StatusText code={m.type} /> · {m.quantity} {m.unit}{m.caseNumber ? ` · ${m.caseNumber}` : ''}
                    </li>
                  ))}
                </ul>
                {lotResult.data.notes.map((n, i) => <p key={i} className="tnum text-xs st-faint">{n}</p>)}
              </>
            ) : null
          ) : null}
        </form>
        <form
          className="grid gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] p-2.5"
          onSubmit={(e) => { e.preventDefault(); if (equipmentId.trim()) setSubmittedEq(equipmentId.trim()); }}
        >
          <p className="text-xs font-semibold">{t.qc_equipmentImpact}</p>
          <Field label={t.qc_equipmentId}><TextInput value={equipmentId} onChange={(e) => setEquipmentId(e.target.value)} dir="ltr" className="tnum" maxLength={64} /></Field>
          <div className="flex flex-wrap gap-1.5">
            <SecondaryButton type="submit">{t.search}</SecondaryButton>
            {submittedEq ? <SecondaryButton type="button" onClick={() => { setSubmittedEq(null); setEquipmentId(''); }}>{t.clearFilters}</SecondaryButton> : null}
          </div>
          {submittedEq ? (
            eqResult.loading && !eqResult.data ? <Skeleton lines={2} /> : eqResult.error ? <ErrorBox error={eqResult.error} onRetry={eqResult.refresh} /> : eqResult.data ? (
              <>
                <p className="tnum text-xs font-semibold">{eqResult.data.equipmentLabel} ({eqResult.data.operations.length})</p>
                <ul className="flex max-h-48 flex-col gap-1 overflow-auto">
                  {eqResult.data.operations.map((o) => (
                    <li key={o.operationId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                      {o.type} · <StatusText code={o.status} />{o.caseNumber ? ` · ${o.caseNumber}` : ''}
                    </li>
                  ))}
                </ul>
                {eqResult.data.notes.map((n, i) => <p key={i} className="tnum text-xs st-faint">{n}</p>)}
              </>
            ) : null
          ) : null}
        </form>
      </div>
    </Section>
  );
}

interface PendingInspection {
  inspectionId: string; caseId: string; caseNumber: string; taskId?: string | null;
  verdict: string; reason?: string | null; templateId?: string | null;
  templateRevisionNumber?: number | null; reviewStatus: string;
  inspectorMembershipId: string; createdAtUtc: string;
  reviewedByMembershipId?: string | null; reviewedAtUtc?: string | null; reviewNote?: string | null;
}

interface ReleaseCheck {
  key: string; status: string; summary: string; sourceDomain: string;
  sourceReference?: string | null; details: string[];
  statusCode?: string; summaryCode?: string; blockerCodes?: string[];
  detailValues?: string[];
}
interface ReleaseReadiness {
  caseId: string; caseNumber: string; decision: string; evaluatedAtUtc: string;
  finalInspectionId?: string | null; checks: ReleaseCheck[];
  blockers: string[]; warnings: string[];
}
interface QualityRelease {
  releaseId: string; caseId: string; caseNumber: string; status: string;
  finalInspectionId?: string | null; templateId?: string | null;
  templateRevisionNumber?: number | null; requestedByMembershipId: string;
  requestedAtUtc: string; requestNote?: string | null;
  decidedByMembershipId?: string | null; decidedAtUtc?: string | null;
  decisionNote?: string | null; restrictedByMembershipId?: string | null;
  restrictedAtUtc?: string | null; restrictionReason?: string | null;
}

function reviewTone(status: string): 'ok' | 'err' | 'warn' | 'mute' {
  if (status === 'Approved') return 'ok';
  if (status === 'Rejected') return 'err';
  if (status === 'ChangesRequested') return 'warn';
  return 'mute';
}

function reviewLabel(t: ReturnType<typeof useLang>['t'], status: string): string {
  if (status === 'Approved') return t.qr_approved;
  if (status === 'Rejected') return t.qr_rejected;
  if (status === 'ChangesRequested') return t.qr_changes;
  return t.qr_pending;
}

/** Resolve a membership id to its roster name; the raw id remains on hover. */
function memberLabel(t: ReturnType<typeof useLang>['t'], members: MemberRow[], id: string): string {
  return members.find((m) => m.membershipId === id)?.userName ?? t.qr_memberUnknown;
}

function releaseTone(status: string): 'ok' | 'err' | 'warn' | 'mute' {
  if (status === 'Ready' || status === 'Approved') return 'ok';
  if (status === 'Blocked' || status === 'Rejected' || status === 'Restricted') return 'err';
  if (status === 'ReadyWithWarnings' || status === 'Pending') return 'warn';
  return 'mute';
}

function releaseLabel(t: ReturnType<typeof useLang>['t'], status: string): string {
  if (status === 'Ready') return t.qr_releaseReady;
  if (status === 'ReadyWithWarnings') return t.qr_releaseWarnings;
  if (status === 'Blocked') return t.qr_releaseBlocked;
  if (status === 'Approved') return t.qr_decisionApproved;
  if (status === 'Pending') return t.qr_decisionPending;
  if (status === 'Rejected') return t.qr_decisionRejected;
  if (status === 'Restricted') return t.qr_decisionRestricted;
  return t.qr_releaseUnknown;
}

const CHECK_LABEL_KEYS: Record<string, string> = {
  'case-identity': 'qr_check_case_identity',
  'design-approval': 'qr_checkDesignApproval',
  production: 'qr_check_production',
  'final-inspection': 'qr_check_final_inspection',
  'inspection-review': 'qr_check_inspection_review',
  'inspection-evidence': 'qr_check_inspection_evidence',
  nonconformances: 'qr_check_nonconformances',
  'quality-holds': 'qr_check_quality_holds',
  'corrective-actions': 'qr_check_corrective_actions',
  'capa-effectiveness': 'qr_check_capa_effectiveness',
};

const SOURCE_LABEL_KEYS: Record<string, string> = {
  case: 'qr_source_case',
  design: 'qr_source_design',
  'production-task': 'qr_source_production_task',
  'quality-inspection': 'qr_source_quality_inspection',
  'quality-template': 'qr_source_quality_template',
  nonconformance: 'qr_source_nonconformance',
  'quality-hold': 'qr_source_quality_hold',
  capa: 'qr_source_capa',
};

/** Readiness text is rebuilt from stable payload codes; the English summary
 *  remains only as the fallback for a server that predates the codes. */
function checkLabel(t: ReturnType<typeof useLang>['t'], check: ReleaseCheck): string {
  const dict = t as unknown as Record<string, string>;
  return dict[CHECK_LABEL_KEYS[check.key] ?? ''] ?? check.key;
}

function sourceLabel(t: ReturnType<typeof useLang>['t'], domain: string): string {
  const dict = t as unknown as Record<string, string>;
  return dict[SOURCE_LABEL_KEYS[domain] ?? ''] ?? domain;
}

function checkStatusLabel(t: ReturnType<typeof useLang>['t'], check: ReleaseCheck): string {
  const dict = t as unknown as Record<string, string>;
  const code = check.statusCode || check.status.toLowerCase();
  return dict[`qr_status_${code}`] ?? check.status;
}

function checkTone(check: ReleaseCheck): PillTone {
  const code = check.statusCode || check.status.toLowerCase();
  if (code === 'pass') return 'ok';
  if (code === 'warning') return 'warn';
  if (code === 'blocked') return 'err';
  return 'mute';
}

function summaryCount(
  lang: ReturnType<typeof useLang>['lang'], values: string[], width: number,
): string {
  return String(formatCount(Math.floor(values.length / width), lang));
}

function checkSummary(
  t: ReturnType<typeof useLang>['t'], lang: ReturnType<typeof useLang>['lang'], check: ReleaseCheck,
): string {
  const code = check.summaryCode;
  if (!code) return check.summary;
  const v = check.detailValues ?? [];
  const dynamic: Record<string, string> = {
    'case-identity.pass': fillTemplate(t.qr_sum_case_pass, [v[0] ?? '', qualityStatusLabel(t, v[1] ?? '')]),
    'case-identity.blocked': fillTemplate(t.qr_sum_case_blocked, [v[0] ?? '', qualityStatusLabel(t, v[1] ?? '')]),
    'production.open': fillTemplate(t.qr_sum_production_open, [summaryCount(lang, v, 2)]),
    'nonconformances.open': fillTemplate(t.qr_sum_ncr_open, [summaryCount(lang, v, 2)]),
    'quality-holds.active': fillTemplate(t.qr_sum_hold_active, [summaryCount(lang, v, 2)]),
    'corrective-actions.unverified': fillTemplate(t.qr_sum_action_unverified, [summaryCount(lang, v, 2)]),
    'capa-effectiveness.ineffective': fillTemplate(t.qr_sum_capa_ineffective, [summaryCount(lang, v, 3)]),
  };
  if (dynamic[code]) return dynamic[code];
  const fixed: Record<string, string> = {
    'design-approval.none': t.qr_sum_design_none,
    'design-approval.not-approved': t.qr_sum_design_not_approved,
    'design-approval.pass': t.qr_sum_design_pass,
    'production.none': t.qr_sum_production_none,
    'production.pass': t.qr_sum_production_pass,
    'final-inspection.none': t.qr_sum_inspection_none,
    'final-inspection.verdict-failed': t.qr_sum_inspection_failed,
    'final-inspection.template-missing': t.qr_sum_template_missing,
    'final-inspection.template-unparsable': t.qr_sum_template_unparsable,
    'final-inspection.plan-incomplete': t.qr_sum_plan_incomplete,
    'final-inspection.observation-failed': t.qr_sum_observation_failed,
    'final-inspection.observation-failed-no-plan': t.qr_sum_observation_failed_no_plan,
    'final-inspection.pass': t.qr_sum_inspection_pass,
    'inspection-review.none': t.qr_sum_review_none,
    'inspection-review.pass': t.qr_sum_review_pass,
    'inspection-review.evidence-changed': t.qr_sum_review_evidence_changed,
    'inspection-review.pending': t.qr_sum_review_pending,
    'inspection-review.rejected': t.qr_sum_review_rejected,
    'inspection-review.changes': t.qr_sum_review_changes,
    'inspection-evidence.present': t.qr_sum_evidence_present,
    'inspection-evidence.missing': t.qr_sum_evidence_missing,
    'inspection-evidence.template-missing': t.qr_sum_template_missing,
    'inspection-evidence.template-unparsable': t.qr_sum_template_unparsable,
    'nonconformances.none': t.qr_sum_ncr_none,
    'nonconformances.all-closed': t.qr_sum_ncr_all_closed,
    'quality-holds.clear': t.qr_sum_hold_clear,
    'corrective-actions.clear': t.qr_sum_action_clear,
    'capa-effectiveness.clear': t.qr_sum_capa_clear,
  };
  return fixed[code] ?? check.summary;
}

/** Correction detail below a ready check, rebuilt from the raw values so a
 *  recorded title/reason stays as entered while enum words are localized. */
function checkDetails(
  t: ReturnType<typeof useLang>['t'], check: ReleaseCheck,
): string[] {
  const v = check.detailValues;
  if (!v || v.length === 0 || !check.summaryCode) return [];
  switch (check.summaryCode) {
    case 'design-approval.not-approved':
      return chunk(v, 3).map(([decision, version, reason]) =>
        `${qualityStatusLabel(t, decision)} · ${fillTemplate(t.qr_detail_version, [version])}${reason ? ` — ${reason}` : ''}`);
    case 'production.open':
    case 'nonconformances.open':
    case 'corrective-actions.unverified':
    case 'final-inspection.plan-incomplete':
    case 'final-inspection.observation-failed':
      return chunk(v, 2).map(([name, status]) =>
        fillTemplate(t.qr_detail_pair, [name, qualityStatusLabel(t, status)]));
    case 'quality-holds.active':
      return chunk(v, 2).map(([scope, reason]) =>
        fillTemplate(t.qr_detail_pair, [tmLabel(t, scope), reason]));
    case 'capa-effectiveness.ineffective':
      return chunk(v, 3).map(([title, status, effectiveness]) =>
        fillTemplate(t.qr_detail_capa, [
          title, qualityStatusLabel(t, status),
          effectiveness ? qualityStatusLabel(t, effectiveness) : t.ca_unreviewed,
        ]));
    case 'final-inspection.observation-failed-no-plan':
      return chunk(v, 4).map(([item, value, unit, result]) =>
        fillTemplate(t.qr_detail_observation, [
          item, unit ? `${value} ${unit}` : value, qualityStatusLabel(t, result),
        ]));
    case 'inspection-evidence.missing':
    case 'inspection-review.rejected':
    case 'inspection-review.changes':
    case 'final-inspection.verdict-failed':
      return v.filter((row) => row.trim().length > 0);
    default:
      return check.details;
  }
}

/** Release-gate state ring: pass-count summary with the decision tone. The
 * count is the reading (pass/total of heterogeneous readiness checks — never
 * averaged into a success claim); the ring itself is decorative geometry. */
function ReleaseRing({ pass, total, decision }: { pass: number; total: number; decision: string }) {
  const pct = total > 0 ? Math.round((pass / total) * 100) : 0;
  const radius = 26;
  const circumference = 2 * Math.PI * radius;
  const stroke = {
    ok: 'var(--ok)', warn: 'var(--warn)', err: 'var(--err)', mute: 'var(--ink-3)',
  }[releaseTone(decision)];
  return (
    <div className="relative grid h-[5.5rem] w-[5.5rem] shrink-0 place-items-center">
      <svg aria-hidden viewBox="0 0 64 64" className="h-[5.5rem] w-[5.5rem] -rotate-90">
        <circle cx="32" cy="32" r={radius} fill="none" stroke="var(--border)" strokeWidth="6" />
        <circle
          cx="32" cy="32" r={radius} fill="none" stroke={stroke} strokeWidth="6" strokeLinecap="round"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - pct / 100)}
          className="transition-[stroke-dashoffset] duration-[var(--dur-panel)] ease-[var(--ease-out)]"
        />
      </svg>
      <span className="tnum absolute text-sm font-bold" aria-label={`${pass}/${total}`}>{pass}/{total}</span>
    </div>
  );
}

function InspectionReviewSection({ members }: { members: MemberRow[] }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const list = useApi<PendingInspection[]>(`/orgs/${orgId}/quality/inspections/pending-review`);
  const [selected, setSelected] = useState<PendingInspection | null>(null);
  const [note, setNote] = useState('');
  const [noteTouched, setNoteTouched] = useState(false);
  const mutation = useMutation();
  const noteValid = note.trim().length >= 3;

  async function act(decision: 'Approve' | 'Reject' | 'ChangesRequested') {
    if (!selected) return;
    if (decision !== 'Approve' && !noteValid) { setNoteTouched(true); return; }
    await mutation.run(
      () => api(`/quality/inspections/${selected.inspectionId}/review`, {
        method: 'POST', body: JSON.stringify({ decision, note: note.trim() || null }),
      }),
      () => { setSelected(null); setNote(''); setNoteTouched(false); list.refresh(); },
    );
  }

  return (
    <Section title={t.qr_pendingReviews} hint={t.qr_pendingHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={4} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.qr_noPending}</Empty> : (
        <ul className="mb-3 flex flex-col gap-1.5">
          {list.data.map((row) => (
            <li key={row.inspectionId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm shadow-[var(--shadow-1)] ps-4">
              <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[reviewTone(row.reviewStatus)]}`} />
              <button type="button" onClick={() => { setSelected(row); setNote(row.reviewNote ?? ''); setNoteTouched(false); }}
                className="w-full min-h-[44px] text-start" aria-expanded={selected?.inspectionId === row.inspectionId}>
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="tnum min-w-0 break-words font-semibold [overflow-wrap:anywhere]">{row.caseNumber}{row.taskId ? ` · ${row.taskId}` : ''}</span>
                  <span className="flex max-w-full flex-wrap gap-1.5">
                    <Pill tone={row.verdict === 'Pass' ? 'ok' : 'err'}>{verdictLabel(t, row.verdict)}</Pill>
                    <Pill tone={reviewTone(row.reviewStatus)}>{reviewLabel(t, row.reviewStatus)}</Pill>
                  </span>
                </span>
                <span className="mt-1 block text-xs st-mute">{row.reason ?? t.qr_noReason}</span>
                <span className="mt-1 block text-xs st-faint">
                  {t.qr_inspector}: <span title={row.inspectorMembershipId}>{memberLabel(t, members, row.inspectorMembershipId)}</span> · {t.qr_created}: {formatDateTime(row.createdAtUtc, lang)}
                  {row.templateId ? ` · ${t.qc_templateShort}: r${row.templateRevisionNumber}` : ''}
                </span>
                {row.reviewedByMembershipId || row.reviewedAtUtc ? (
                  <span className="mt-0.5 block text-xs st-faint">
                    {t.qr_decidedBy}: {row.reviewedByMembershipId
                      ? <span title={row.reviewedByMembershipId}>{memberLabel(t, members, row.reviewedByMembershipId)}</span>
                      : '—'}
                    {row.reviewedAtUtc ? ` · ${formatDateTime(row.reviewedAtUtc, lang)}` : ''}
                  </span>
                ) : null}
              </button>
              {selected?.inspectionId === row.inspectionId ? (
                <div className="mt-2 flex flex-col gap-1.5 border-t border-[var(--border)] pt-2">
                  <Field label={t.qr_reviewNote}>
                    <TextArea value={note} onChange={(e) => setNote(e.target.value)}
                      onBlur={() => setNoteTouched(true)} maxLength={1000}
                      aria-invalid={noteTouched && !noteValid} />
                  </Field>
                  {noteTouched && !noteValid ? <p role="alert" className="text-xs st-err">{t.qr_noteRequired}</p> : null}
                  <div className="flex flex-wrap gap-1.5">
                    <Button type="button" className="!min-h-[44px] !bg-[var(--ok)] !px-3 !text-xs hover:!brightness-110" disabled={mutation.busy} onClick={() => void act('Approve')}>{t.qr_approve}</Button>
                    <Button type="button" variant="secondary" className="!min-h-[44px] !px-3 !text-xs" disabled={mutation.busy || !noteValid} onClick={() => void act('ChangesRequested')}>{t.qr_requestChanges}</Button>
                    <Button type="button" variant="destructive" className="!min-h-[44px] !px-3 !text-xs" disabled={mutation.busy || !noteValid} onClick={() => void act('Reject')}>{t.qr_reject}</Button>
                  </div>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function QualityReleaseSection({ members }: { members: MemberRow[] }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [caseId, setCaseId] = useState('');
  const [submitted, setSubmitted] = useState<string | null>(null);
  // Q-07: the request note and the decision note are separate fields — deciding
  // must never silently resubmit the requester's text as the approver's note.
  const [requestNote, setRequestNote] = useState('');
  const [decisionNote, setDecisionNote] = useState('');
  const [restriction, setRestriction] = useState('');
  const [restrictionAttempted, setRestrictionAttempted] = useState(false);
  const [restrictTarget, setRestrictTarget] = useState<string | null>(null);
  const readiness = useApi<ReleaseReadiness>(submitted
    ? `/orgs/${orgId}/quality/releases/readiness?caseId=${encodeURIComponent(submitted)}` : null);
  const releases = useApi<QualityRelease[]>(submitted
    ? `/cases/${encodeURIComponent(submitted)}/quality-releases` : null);
  const mutation = useMutation();
  const mutationErrorRef = useRef<HTMLDivElement | null>(null);

  // A rejected release action (blocked readiness, stale state) surfaces as a
  // localized box; move focus into it so the recovery path is announced and
  // one keystroke away.
  useEffect(() => {
    if (mutation.error && !mutation.busy) mutationErrorRef.current?.focus({ preventScroll: true });
  }, [mutation.error, mutation.busy]);

  // A new evaluation starts from a clean decision/restriction form.
  useEffect(() => {
    setDecisionNote('');
    setRestriction('');
    setRestrictionAttempted(false);
    setRestrictTarget(null);
  }, [submitted]);

  function refresh() {
    readiness.refresh();
    releases.refresh();
  }

  /** A 409 from the release endpoints means blocked readiness (or an already
   *  decided release) — the generic conflict copy ("refresh and retry") would
   *  mislead, so name the real recovery: resolve the listed items first. */
  function blockedOrOriginal(err: unknown): unknown {
    if (err instanceof ApiError && err.problem.status === 409) return new Error(t.qr_releaseBlockedHint);
    return err;
  }

  async function requestRelease() {
    if (!submitted) return;
    const ok = await mutation.run(
      () => api(`/cases/${encodeURIComponent(submitted)}/quality-releases`, {
        method: 'POST', body: JSON.stringify({ note: requestNote.trim() || null }),
      }).catch((err) => { throw blockedOrOriginal(err); }),
      refresh,
    );
    if (ok) setRequestNote('');
  }

  async function decide(releaseId: string, decision: 'Approve' | 'Reject') {
    const ok = await mutation.run(
      () => api(`/quality/releases/${releaseId}/decision`, {
        method: 'POST', body: JSON.stringify({ decision, note: decisionNote.trim() || null }),
      }).catch((err) => { throw blockedOrOriginal(err); }),
      refresh,
    );
    if (ok) setDecisionNote('');
  }

  async function restrict(releaseId: string) {
    const ok = await mutation.run(
      () => api(`/quality/releases/${releaseId}/restrict`, {
        method: 'POST', body: JSON.stringify({ reason: restriction.trim() }),
      }),
      refresh,
    );
    if (ok) { setRestriction(''); setRestrictionAttempted(false); setRestrictTarget(null); }
  }

  const blockingRelease = (releases.data ?? []).find((r) => r.status === 'Pending' || r.status === 'Approved');
  const hasBlockingRelease = blockingRelease != null;
  const canRequest = readiness.data && (readiness.data.decision === 'Ready' || readiness.data.decision === 'ReadyWithWarnings') && !hasBlockingRelease;
  const decisionNoteValid = decisionNote.trim().length >= 3;
  const evaluatedChecks = readiness.data?.checks ?? [];
  const statusCodeOf = (c: ReleaseCheck) => c.statusCode || c.status.toLowerCase();
  const passedCount = evaluatedChecks.filter((c) => statusCodeOf(c) === 'pass').length;
  const blockedChecks = evaluatedChecks.filter((c) => statusCodeOf(c) === 'blocked');
  const warningChecks = evaluatedChecks.filter((c) => {
    const code = statusCodeOf(c);
    return code === 'warning' || code === 'unknown';
  });

  return (
    <Section title={t.qr_releaseTitle} hint={t.qr_releaseHint}>
      <form className="mb-3 flex flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row"
        onSubmit={(e) => {
          e.preventDefault();
          const next = caseId.trim();
          if (!next) return;
          if (next === submitted) { readiness.refresh(); releases.refresh(); }
          else setSubmitted(next);
        }}>
        <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)}
          placeholder={t.qr_caseId} dir="ltr" aria-label={t.qr_caseId} className="tnum flex-1" maxLength={64} />
        <SecondaryButton type="submit">{t.qr_evaluate}</SecondaryButton>
      </form>
      {mutation.error ? <div ref={mutationErrorRef} tabIndex={-1} className="mb-2 outline-none"><ErrorBox error={mutation.error} /></div> : null}
      {!submitted ? <Empty title={t.qr_releaseTitle}>{t.qr_noChecks}</Empty> : readiness.loading && !readiness.data ? <Skeleton lines={4} /> : readiness.error && !readiness.data ? (
        readiness.error instanceof ApiError && readiness.error.problem.status === 403 ? (
          <Empty title={t.qr_releaseTitle}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={readiness.error} onRetry={readiness.refresh} />
        )
      ) : readiness.data ? (
        <div className="mb-3">
          <div className="mb-3 flex flex-wrap items-center gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
            <ReleaseRing
              pass={passedCount}
              total={readiness.data.checks.length}
              decision={readiness.data.decision}
            />
            <div className="min-w-0 flex-1">
              <p className="text-[0.6rem] font-semibold uppercase tracking-wide st-faint">{t.qr_check}</p>
              <p className="tnum break-words font-display text-base font-bold">{readiness.data.caseNumber}</p>
              <p className="tnum text-xs st-mute">
                {passedCount}/{readiness.data.checks.length}
              </p>
              <p className="tnum mt-0.5 text-[0.62rem] st-faint">{formatDateTime(readiness.data.evaluatedAtUtc, lang)}</p>
            </div>
            <div className="flex flex-wrap items-center gap-1.5">
              <Pill tone={releaseTone(readiness.data.decision)}>{releaseLabel(t, readiness.data.decision)}</Pill>
              {blockedChecks.length > 0 ? (
                <Pill tone="err">{t.qr_releaseBlocked}: <span className="tnum">{formatCount(blockedChecks.length, lang)}</span></Pill>
              ) : null}
              {warningChecks.length > 0 ? (
                <Pill tone="warn">{t.qr_releaseWarnings}: <span className="tnum">{formatCount(warningChecks.length, lang)}</span></Pill>
              ) : null}
            </div>
          </div>
          <div className="max-h-[60vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={t.qr_releaseTitle}>
            <table className="w-full min-w-[34rem] text-sm">
              <TableCaption>{t.qr_releaseTitle}</TableCaption>
              <thead><tr className="text-[11px] font-semibold uppercase tracking-wide st-mute">
                <th scope="col" className="sticky top-0 z-[1] bg-[var(--surface-tint)] p-2 text-start">{t.qr_check}</th>
                <th scope="col" className="sticky top-0 z-[1] bg-[var(--surface-tint)] p-2 text-start">{t.qr_status}</th>
                <th scope="col" className="sticky top-0 z-[1] bg-[var(--surface-tint)] p-2 text-start">{t.qr_source}</th>
                <th scope="col" className="sticky top-0 z-[1] bg-[var(--surface-tint)] p-2 text-start">{t.qr_details}</th>
              </tr></thead>
              <tbody>
                {readiness.data.checks.map((c) => {
                  const details = checkDetails(t, c);
                  return (
                    <tr key={c.key} className="border-t border-[var(--border)] align-top transition-colors hover:bg-[var(--surface-tint)]">
                      <td className="p-2 font-semibold">{checkLabel(t, c)}</td>
                      <td className="p-2"><Pill tone={checkTone(c)}>{checkStatusLabel(t, c)}</Pill></td>
                      <td className="p-2 text-xs st-mute">{sourceLabel(t, c.sourceDomain)}{c.sourceReference ? <span className="block text-xs st-faint" dir="ltr">{c.sourceReference}</span> : null}</td>
                      <td className="p-2 text-xs">{checkSummary(t, lang, c)}{details.length > 0 ? <ul className="mt-1 list-disc ps-4 st-faint">{details.map((d, i) => <li key={i}>{d}</li>)}</ul> : null}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          {blockedChecks.length > 0 ? (
            <ul className="mt-2.5 flex flex-col gap-1.5">
              {blockedChecks.map((c, i) => (
                <li key={c.key} className="flex items-start gap-2 rounded-[var(--r-sm)] border border-[var(--err)]/40 border-s-[3px] border-s-[var(--err)] bg-[var(--err-soft)] px-2.5 py-2 text-xs st-err">
                  <span aria-hidden className="tnum mt-px grid h-4 w-4 shrink-0 place-items-center rounded-full bg-[var(--err)] text-[0.58rem] font-bold text-white">{formatCount(i + 1, lang)}</span>
                  <span className="min-w-0"><span className="font-semibold">{t.qr_releaseBlocked}: </span>{checkLabel(t, c)} — {checkSummary(t, lang, c)}</span>
                </li>
              ))}
            </ul>
          ) : null}
          {warningChecks.length > 0 ? (
            <ul className="mt-2 flex flex-col gap-1.5">
              {warningChecks.map((c) => (
                <li key={c.key} className="flex items-start gap-2 rounded-[var(--r-sm)] border border-[var(--warn)]/40 border-s-[3px] border-s-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-2 text-xs text-[var(--warn)]">
                  <span aria-hidden className="mt-px grid h-4 w-4 shrink-0 place-items-center rounded-full bg-[var(--warn)] text-[0.58rem] font-bold text-white">!</span>
                  <span className="min-w-0"><span className="font-semibold">{t.qr_releaseWarnings}: </span><span className="st-mute">{checkLabel(t, c)} — {checkSummary(t, lang, c)}</span></span>
                </li>
              ))}
            </ul>
          ) : null}
          {hasBlockingRelease ? <p className="mt-2 text-xs st-mute">{t.qr_releases}: {releaseLabel(t, blockingRelease!.status)}</p> : null}
          <div className="mt-3 flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <Field label={t.qr_requestNote}><TextArea value={requestNote} onChange={(e) => setRequestNote(e.target.value)} maxLength={1000} /></Field>
            <div className="flex flex-wrap items-center gap-2">
              <Button type="button" className="!min-h-[44px] !px-3.5 !text-xs" disabled={mutation.busy || !canRequest} title={!canRequest ? t.qr_releaseBlocked : undefined} onClick={() => void requestRelease()}>{t.qr_requestRelease}</Button>
              {!canRequest ? (
                <p role="status" className="form-feedback text-xs" data-kind="error">
                  {hasBlockingRelease ? `${t.qr_releases}: ${releaseLabel(t, blockingRelease!.status)}` : t.qr_releaseBlockedHint}
                </p>
              ) : null}
            </div>
          </div>
        </div>
      ) : null}

      {submitted ? (
        <div>
          <h3 className="mb-1 text-sm font-semibold">{t.qr_releases}</h3>
          {releases.loading && !releases.data ? <Skeleton lines={2} /> : releases.error && !releases.data ? <ErrorBox error={releases.error} onRetry={releases.refresh} /> : !releases.data || releases.data.length === 0 ? <p className="text-xs st-mute">{t.qr_noReleases}</p> : (
            <ul className="flex flex-col gap-1.5">
              {releases.data.map((r) => (
                <li key={r.releaseId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="tnum font-semibold">{r.releaseId}</span>
                    <Pill tone={releaseTone(r.status)}>{releaseLabel(t, r.status)}</Pill>
                  </div>
                  <p className="mt-1 text-xs st-mute">
                    {t.qr_requestedBy}: <span title={r.requestedByMembershipId}>{memberLabel(t, members, r.requestedByMembershipId)}</span> · {formatDateTime(r.requestedAtUtc, lang)}
                    {r.requestNote ? ` · ${r.requestNote}` : ''}
                  </p>
                  {r.decidedByMembershipId ? <p className="text-xs st-faint">{t.qr_decidedBy}: <span title={r.decidedByMembershipId}>{memberLabel(t, members, r.decidedByMembershipId)}</span>{r.decidedAtUtc ? ` · ${formatDateTime(r.decidedAtUtc, lang)}` : ''}{r.decisionNote ? ` · ${r.decisionNote}` : ''}</p> : null}
                  {r.restrictionReason ? <p className="text-xs st-err">{t.qr_restriction}: {r.restrictionReason}</p> : null}
                  {r.status === 'Pending' ? (
                    <div className="mt-2 flex flex-col gap-1.5">
                      <Field label={t.qr_note}>
                        <TextArea value={decisionNote} onChange={(e) => setDecisionNote(e.target.value)} maxLength={1000} />
                      </Field>
                      <div className="flex flex-wrap items-center gap-1.5">
                        <SecondaryButton type="button" disabled={mutation.busy || readiness.data?.decision === 'Blocked'} title={readiness.data?.decision === 'Blocked' ? t.qr_releaseBlocked : undefined} onClick={() => void decide(r.releaseId, 'Approve')}>{t.qr_approveRelease}</SecondaryButton>
                        <SecondaryButton type="button" disabled={mutation.busy || !decisionNoteValid} title={!decisionNoteValid ? t.qr_noteRequired : undefined} onClick={() => void decide(r.releaseId, 'Reject')}>{t.qr_rejectRelease}</SecondaryButton>
                        {!decisionNoteValid ? <span className="text-[0.65rem] st-faint">{t.qr_noteRequired}</span> : null}
                      </div>
                    </div>
                  ) : null}
                  {r.status === 'Approved' ? (
                    <div className="mt-2 flex flex-col gap-1.5">
                      <Field label={t.qr_restrictionReason}>
                        <TextInput value={restriction} onChange={(e) => setRestriction(e.target.value)}
                          onBlur={() => setRestrictionAttempted(true)} maxLength={1000}
                          aria-invalid={restrictionAttempted && restriction.trim().length < 3} />
                      </Field>
                      <div>
                        <SecondaryButton type="button" disabled={mutation.busy}
                          onClick={() => { setRestrictionAttempted(true); if (restriction.trim().length >= 3) setRestrictTarget(r.releaseId); }}>
                          {t.qr_restrictRelease}
                        </SecondaryButton>
                      </div>
                      {restrictionAttempted && restriction.trim().length < 3 ? <p role="alert" className="text-[0.65rem] st-err">{t.qr_noteRequired}</p> : null}
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
        </div>
      ) : null}
      {restrictTarget ? (
        <ConfirmDialog
          title={t.qr_restrictConfirmTitle}
          body={t.qr_restrictConfirmBody}
          confirmLabel={t.qr_restrictRelease}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onCancel={() => setRestrictTarget(null)}
          onConfirm={() => void restrict(restrictTarget)}
        />
      ) : null}
    </Section>
  );
}

/* ---------------------------------------------------------------------------
 * Presentation helpers. Local to this page: they encode the analytics-surface
 * language (pill segmented tabs, tone-accented stat tiles, calendar-day
 * normalisation) without touching the shared UI kit.
 * ------------------------------------------------------------------------- */

const statAccent: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  craft: 'bg-[var(--craft)]',
  mute: 'bg-[var(--accent)]',
};

/** Local date -> `YYYY-MM-DD`, matching what `<input type="date">` posts. */
function isoDay(date?: Date): string {
  if (!date) return '';
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/** Pill segmented control with a sliding active indicator (RTL-safe). Wraps on
 *  narrow viewports instead of hiding trailing tabs in a scroll strip, so the
 *  indicator is measured in both axes. */
function SegmentedTabs<T extends string>({ ariaLabel, value, items, onChange }: {
  ariaLabel: string;
  value: T;
  items: { id: T; label: string }[];
  onChange: (next: T) => void;
}) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activeRef = useRef<HTMLButtonElement | null>(null);
  const [box, setBox] = useState({ left: 0, top: 0, width: 0, height: 0 });

  // Measured after every render so label/font-width changes and wrapped rows
  // keep the pill aligned; state is guarded so re-measuring cannot loop.
  useLayoutEffect(() => {
    const measure = () => {
      const el = activeRef.current;
      const track = trackRef.current;
      if (!el || !track) return;
      const t = track.getBoundingClientRect();
      const r = el.getBoundingClientRect();
      const next = {
        left: r.left - t.left - track.clientLeft,
        top: r.top - t.top - track.clientTop,
        width: r.width,
        height: r.height,
      };
      setBox((prev) => (prev.left === next.left && prev.top === next.top
        && prev.width === next.width && prev.height === next.height ? prev : next));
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
      className="relative mb-4 flex flex-wrap gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 shadow-[var(--shadow-1)]"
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
      {box.height > 0 ? (
        <span
          aria-hidden
          className="pointer-events-none absolute rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[left,top,width,height] duration-200 ease-[var(--ease-out)] motion-reduce:transition-none"
          style={{ left: box.left, top: box.top, width: box.width, height: box.height }}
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
