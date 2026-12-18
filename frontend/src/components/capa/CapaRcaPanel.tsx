// Module 08: structured RCA tooling — Five Whys (branching), Fishbone,
// Fault Tree (acyclic, top-event connected) and Cause-Effect mapping.
// The server validates every structure; these editors only collect facts.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { CapaInvestigationView, CapaRcaAnalysisView } from './types';
import {
  CAUSE_EFFECT_KINDS, CAUSE_EFFECT_RELATIONSHIPS, FAULT_GATES, FAULT_NODE_TYPES,
  FISHBONE_STATES, humanize, splitIds,
} from './shared';

const METHOD_META: Record<string, { slug: string; labelKey: string }> = {
  FiveWhys: { slug: 'five-whys', labelKey: 'capa_rca_five' },
  Fishbone: { slug: 'fishbone', labelKey: 'capa_rca_fishbone' },
  FaultTree: { slug: 'fault-tree', labelKey: 'capa_rca_fault' },
  CauseEffectMapping: { slug: 'cause-effect', labelKey: 'capa_rca_mapping' },
};

function newId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  return '00000000-0000-4000-8000-' + Math.floor(Math.random() * 1e12).toString(16).padStart(12, '0');
}

function parseExisting<T>(a: CapaRcaAnalysisView | undefined): Partial<T> {
  if (!a || !a.data || typeof a.data !== 'object') return {};
  return a.data as Partial<T>;
}

export function CapaRcaPanel({
  orgId, capaId, can, open, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const investigations = useApi<CapaInvestigationView[]>(`/orgs/${orgId}/capa/${capaId}/investigations`);
  const latestInv = (investigations.data ?? []).slice().sort((a, b) =>
    (b.createdAtUtc ?? '').localeCompare(a.createdAtUtc ?? ''))[0] ?? null;
  const analyses = useApi<CapaRcaAnalysisView[]>(latestInv
    ? `/orgs/${orgId}/capa/investigations/${latestInv.investigationId}/analysis` : null);
  const [creating, setCreating] = useState<string | null>(null);
  const [editing, setEditing] = useState<CapaRcaAnalysisView | null>(null);

  if (!latestInv) {
    return <Section title={t.capa_ws_rca}><p className="text-sm st-mute">{t.capa_iv_none}</p></Section>;
  }
  const canEdit = can('capa.manage') && open && !['Concluded', 'Inconclusive', 'Cancelled'].includes(latestInv.status);
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.capa_ws_rca}
        action={canEdit ? (
          <div className="flex flex-wrap gap-2">
            {Object.entries(METHOD_META).map(([method, meta]) => (
              <Button key={method} type="button" onClick={() => { setEditing(null); setCreating(method); }}>
                {(t as unknown as Record<string, string>)[meta.labelKey] ?? humanize(method)}
              </Button>
            ))}
          </div>
        ) : null}>
        {analyses.error && !analyses.data ? <ErrorBox error={analyses.error} onRetry={analyses.refresh} /> : null}
        {analyses.loading && !analyses.data ? <Skeleton lines={3} /> : null}
        {analyses.data && analyses.data.length === 0 ? <p className="text-sm st-mute">{t.capa_rca_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(analyses.data ?? []).map((a) => (
            <li key={a.analysisId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{a.title}</div>
                  <div className="text-xs st-mute">{humanize(a.method)} v{a.methodVersion} · {humanize(a.status)}</div>
                </div>
                {canEdit ? (
                  <Button type="button" onClick={() => { setCreating(null); setEditing(a); }}>{t.capa_rca_edit}</Button>
                ) : null}
              </div>
              <RcaSummary analysis={a} />
            </li>
          ))}
        </ul>
      </Section>
      {creating && METHOD_META[creating] ? (
        <RcaBuilder key={`new-${creating}`} orgId={orgId} invId={latestInv.investigationId}
          method={creating} onSaved={() => { setCreating(null); analyses.refresh(); onChanged(); }}
          onCancel={() => setCreating(null)} />
      ) : null}
      {editing ? (
        <RcaBuilder key={`edit-${editing.analysisId}-${editing.rowVersion}`} orgId={orgId} invId={latestInv.investigationId}
          method={editing.method} analysis={editing}
          onSaved={() => { setEditing(null); analyses.refresh(); onChanged(); }}
          onCancel={() => setEditing(null)} />
      ) : null}
    </div>
  );
}

function RcaSummary({ analysis }: { analysis: CapaRcaAnalysisView }) {
  const data = (analysis.data ?? {}) as Record<string, unknown>;
  if (analysis.method === 'FiveWhys') {
    const chains = Array.isArray(data.chains) ? data.chains as { title?: string; steps?: unknown[] }[] : [];
    return <div className="mt-2 text-xs st-mute">{chains.length} · {chains.map((c) => c.title ?? '—').join(', ')}</div>;
  }
  if (analysis.method === 'Fishbone') {
    const cats = Array.isArray(data.categories) ? data.categories as { name?: string; causes?: unknown[] }[] : [];
    return <div className="mt-2 text-xs st-mute">{cats.map((c) => `${c.name ?? '—'} (${c.causes?.length ?? 0})`).join(', ')}</div>;
  }
  if (analysis.method === 'FaultTree') {
    const nodes = Array.isArray(data.nodes) ? data.nodes : [];
    const edges = Array.isArray(data.edges) ? data.edges : [];
    return <div className="mt-2 text-xs st-mute">{nodes.length} nodes · {edges.length} edges</div>;
  }
  const links = Array.isArray(data.links) ? data.links : [];
  return <div className="mt-2 text-xs st-mute">{links.length} links</div>;
}

function RcaBuilder({
  orgId, invId, method, analysis, onSaved, onCancel,
}: {
  orgId: string; invId: string; method: string; analysis?: CapaRcaAnalysisView;
  onSaved: () => void; onCancel: () => void;
}) {
  const { t } = useLang();
  const meta = METHOD_META[method];
  if (method === 'FiveWhys') return <FiveWhysBuilder orgId={orgId} invId={invId} slug={meta.slug} analysis={analysis} onSaved={onSaved} onCancel={onCancel} titleText={t.capa_rca_five} />;
  if (method === 'Fishbone') return <FishboneBuilder orgId={orgId} invId={invId} slug={meta.slug} analysis={analysis} onSaved={onSaved} onCancel={onCancel} titleText={t.capa_rca_fishbone} />;
  if (method === 'FaultTree') return <FaultTreeBuilder orgId={orgId} invId={invId} slug={meta.slug} analysis={analysis} onSaved={onSaved} onCancel={onCancel} titleText={t.capa_rca_fault} />;
  return <CauseEffectBuilder orgId={orgId} invId={invId} slug={meta.slug} analysis={analysis} onSaved={onSaved} onCancel={onCancel} titleText={t.capa_rca_mapping} />;
}

function TitleStatus({ title, setTitle, status, setStatus, t }: {
  title: string; setTitle: (v: string) => void; status: string; setStatus: (v: string) => void;
  t: ReturnType<typeof useLang>['t'];
}) {
  return (
    <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
      <Field label={t.capa_rca_title}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
      <Field label={t.capa_rca_status}>
        <Select value={status} onChange={(e) => setStatus(e.target.value)}>
          {['Draft', 'Active', 'Completed'].map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
        </Select>
      </Field>
    </div>
  );
}

async function saveAnalysis(orgId: string, invId: string, slug: string, technique: string,
  title: string, status: string, data: unknown, analysis?: CapaRcaAnalysisView) {
  if (analysis) {
    return api(`/orgs/${orgId}/capa/${slug}/${analysis.analysisId}`, {
      method: 'PUT',
      body: JSON.stringify({ title, data, status, expectedRowVersion: analysis.rowVersion }),
    });
  }
  return api(`/orgs/${orgId}/capa/investigations/${invId}/${technique}`, {
    method: 'POST',
    body: JSON.stringify({ title, data, status, expectedRowVersion: null }),
  });
}

function BuilderFrame({
  title, methodLabel, mutation, onCancel, onSave, children, t, saveLabel,
}: {
  title: string; methodLabel: string; mutation: ReturnType<typeof useMutation>;
  onCancel: () => void; onSave: () => void; children: React.ReactNode;
  t: ReturnType<typeof useLang>['t']; saveLabel: string;
}) {
  return (
    <Section title={`${methodLabel} — ${title || '…'}`}>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="flex flex-col gap-3">{children}</div>
      <div className="mt-3 flex flex-wrap justify-end gap-2">
        <Button type="button" onClick={onCancel}>{t.capa_cancel}</Button>
        <Button type="button" disabled={mutation.busy} onClick={onSave}>{saveLabel}</Button>
      </div>
    </Section>
  );
}

type FiveStep = { stepId: string; question: string; answer: string; parentStepId: string; evidence: string; assumption: string };
type FiveChain = { chainId: string; title: string; steps: FiveStep[] };

function FiveWhysBuilder({
  orgId, invId, slug, analysis, onSaved, onCancel, titleText,
}: {
  orgId: string; invId: string; slug: string; analysis?: CapaRcaAnalysisView;
  onSaved: () => void; onCancel: () => void; titleText: string;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const existing = parseExisting<{ chains: { chainId: string; title: string; steps: { stepId: string; question: string; answer: string; parentStepId?: string | null; evidenceIds?: string[]; assumptionNote?: string | null }[] }[] }>(analysis);
  const [title, setTitle] = useState(analysis?.title ?? '');
  const [status, setStatus] = useState(analysis?.status ?? 'Active');
  const [chains, setChains] = useState<FiveChain[]>(() => {
    if (existing.chains?.length) return existing.chains.map((c) => ({
      chainId: c.chainId, title: c.title,
      steps: c.steps.map((s) => ({
        stepId: s.stepId, question: s.question, answer: s.answer,
        parentStepId: s.parentStepId ?? '', evidence: (s.evidenceIds ?? []).join(', '),
        assumption: s.assumptionNote ?? '',
      })),
    }));
    return [newChain()];
  });
  function newChain(): FiveChain {
    return { chainId: newId(), title: '', steps: [newStep()] };
  }
  function newStep(): FiveStep {
    return { stepId: newId(), question: '', answer: '', parentStepId: '', evidence: '', assumption: '' };
  }
  function updateChain(ci: number, patch: Partial<FiveChain>) {
    setChains((prev) => prev.map((c, i) => i === ci ? { ...c, ...patch } : c));
  }
  function updateStep(ci: number, si: number, patch: Partial<FiveStep>) {
    setChains((prev) => prev.map((c, i) => i !== ci ? c : {
      ...c, steps: c.steps.map((s, j) => j === si ? { ...s, ...patch } : s),
    }));
  }
  async function save() {
    const data = {
      chains: chains.map((c) => ({
        chainId: c.chainId, title: c.title.trim(),
        steps: c.steps.map((s) => ({
          stepId: s.stepId, question: s.question.trim(), answer: s.answer.trim(),
          parentStepId: s.parentStepId || null,
          evidenceIds: splitIds(s.evidence), assumptionNote: s.assumption.trim() || undefined,
        })),
      })),
    };
    await mutation.run(() => saveAnalysis(orgId, invId, slug, 'five-whys', title.trim(), status, data, analysis), onSaved);
  }
  return (
    <BuilderFrame title={title} methodLabel={titleText} mutation={mutation} onCancel={onCancel}
      onSave={() => void save()} t={t} saveLabel={analysis ? t.capa_rca_update : t.capa_rca_save}>
      <TitleStatus title={title} setTitle={setTitle} status={status} setStatus={setStatus} t={t} />
      <div className="flex flex-wrap gap-2">
        <Button type="button" onClick={() => setChains((prev) => [...prev, newChain()])}>{t.capa_rca_add_chain}</Button>
      </div>
      {chains.map((chain, ci) => (
        <div key={chain.chainId} className="flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
          <div className="flex flex-wrap items-end gap-2">
            <div className="min-w-[200px] flex-1">
              <Field label={t.capa_rca_chain_title}><TextInput value={chain.title} onChange={(e) => updateChain(ci, { title: e.target.value })} maxLength={200} /></Field>
            </div>
            {chains.length > 1 ? (
              <Button type="button" onClick={() => setChains((prev) => prev.filter((_, i) => i !== ci))}>{t.capa_src_remove}</Button>
            ) : null}
          </div>
          {chain.steps.map((step, si) => (
            <div key={step.stepId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
              <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                <Field label={`${t.capa_rca_step_q} ${si + 1}`}><TextInput value={step.question} onChange={(e) => updateStep(ci, si, { question: e.target.value })} maxLength={500} /></Field>
                <Field label={t.capa_rca_step_a}><TextInput value={step.answer} onChange={(e) => updateStep(ci, si, { answer: e.target.value })} maxLength={2000} /></Field>
                <Field label={t.capa_rca_step_parent}>
                  <Select value={step.parentStepId} onChange={(e) => updateStep(ci, si, { parentStepId: e.target.value })}>
                    <option value="">—</option>
                    {chain.steps.slice(0, si).map((p, pi) => <option key={p.stepId} value={p.stepId}>{`${pi + 1}. ${p.question}`}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_rca_evidence_note}><TextInput value={step.evidence} onChange={(e) => updateStep(ci, si, { evidence: e.target.value })} /></Field>
                <Field label={t.capa_rca_notes}><TextInput value={step.assumption} onChange={(e) => updateStep(ci, si, { assumption: e.target.value })} maxLength={500} /></Field>
              </div>
              {chain.steps.length > 1 ? (
                <div className="mt-2"><Button type="button" onClick={() => setChains((prev) => prev.map((c, i) => i !== ci ? c : { ...c, steps: c.steps.filter((_, j) => j !== si) }))}>{t.capa_src_remove}</Button></div>
              ) : null}
            </div>
          ))}
          <div><Button type="button" onClick={() => updateChain(ci, { steps: [...chain.steps, { ...newStep(), parentStepId: chain.steps[chain.steps.length - 1]?.stepId ?? '' }] })}>{t.capa_rca_add_step}</Button></div>
        </div>
      ))}
    </BuilderFrame>
  );
}

type FishSub = { subCauseId: string; description: string; validationState: string; evidence: string };
type FishCause = { causeId: string; description: string; validationState: string; evidence: string; subCauses: FishSub[] };
type FishCategory = { categoryId: string; name: string; causes: FishCause[] };

function FishboneBuilder({
  orgId, invId, slug, analysis, onSaved, onCancel, titleText,
}: {
  orgId: string; invId: string; slug: string; analysis?: CapaRcaAnalysisView;
  onSaved: () => void; onCancel: () => void; titleText: string;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const existing = parseExisting<{ categories: { categoryId: string; name: string; causes: { causeId: string; description: string; validationState?: string; evidenceIds?: string[]; subCauses?: { subCauseId: string; description: string; validationState?: string; evidenceIds?: string[] }[] }[] }[] }>(analysis);
  const [title, setTitle] = useState(analysis?.title ?? '');
  const [status, setStatus] = useState(analysis?.status ?? 'Active');
  const [categories, setCategories] = useState<FishCategory[]>(() => {
    if (existing.categories?.length) return existing.categories.map((c) => ({
      categoryId: c.categoryId, name: c.name,
      causes: (c.causes ?? []).map((x) => ({
        causeId: x.causeId, description: x.description, validationState: x.validationState ?? 'Unvalidated',
        evidence: (x.evidenceIds ?? []).join(', '),
        subCauses: (x.subCauses ?? []).map((s) => ({
          subCauseId: s.subCauseId, description: s.description,
          validationState: s.validationState ?? 'Unvalidated', evidence: (s.evidenceIds ?? []).join(', '),
        })),
      })),
    }));
    return [newCategory('People'), newCategory('Process')];
  });
  function newCategory(name = ''): FishCategory {
    return { categoryId: newId(), name, causes: [{ causeId: newId(), description: '', validationState: 'Unvalidated', evidence: '', subCauses: [] }] };
  }
  function patchCategory(ci: number, updater: (c: FishCategory) => FishCategory) {
    setCategories((prev) => prev.map((c, i) => i === ci ? updater(c) : c));
  }
  async function save() {
    const data = {
      categories: categories.map((c) => ({
        categoryId: c.categoryId, name: c.name.trim(),
        causes: c.causes.map((x) => ({
          causeId: x.causeId, description: x.description.trim(), validationState: x.validationState,
          evidenceIds: splitIds(x.evidence),
          subCauses: x.subCauses.map((s) => ({
            subCauseId: s.subCauseId, description: s.description.trim(),
            validationState: s.validationState, evidenceIds: splitIds(s.evidence),
          })),
        })),
      })),
    };
    await mutation.run(() => saveAnalysis(orgId, invId, slug, 'fishbone', title.trim(), status, data, analysis), onSaved);
  }
  return (
    <BuilderFrame title={title} methodLabel={titleText} mutation={mutation} onCancel={onCancel}
      onSave={() => void save()} t={t} saveLabel={analysis ? t.capa_rca_update : t.capa_rca_save}>
      <TitleStatus title={title} setTitle={setTitle} status={status} setStatus={setStatus} t={t} />
      <div><Button type="button" onClick={() => setCategories((prev) => [...prev, newCategory()])}>{t.capa_rca_add_category}</Button></div>
      {categories.map((cat, ci) => (
        <div key={cat.categoryId} className="flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
          <div className="flex flex-wrap items-end gap-2">
            <div className="min-w-[180px] flex-1">
              <Field label={t.capa_rca_category}><TextInput value={cat.name} onChange={(e) => patchCategory(ci, (c) => ({ ...c, name: e.target.value }))} maxLength={120} /></Field>
            </div>
            {categories.length > 1 ? (
              <Button type="button" onClick={() => setCategories((prev) => prev.filter((_, i) => i !== ci))}>{t.capa_src_remove}</Button>
            ) : null}
          </div>
          {cat.causes.map((cause, xi) => (
            <div key={cause.causeId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
              <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                <Field label={t.capa_rca_cause}><TextInput value={cause.description} onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i === xi ? { ...x, description: e.target.value } : x) }))} maxLength={1000} /></Field>
                <Field label={t.capa_rca_validation}>
                  <Select value={cause.validationState}
                    onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i === xi ? { ...x, validationState: e.target.value } : x) }))}>
                    {FISHBONE_STATES.map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
                  </Select>
                </Field>
                <Field label={t.capa_rca_evidence_note}><TextInput value={cause.evidence} onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i === xi ? { ...x, evidence: e.target.value } : x) }))} /></Field>
              </div>
              <div className="mt-2 flex flex-col gap-2">
                {cause.subCauses.map((sub, si) => (
                  <div key={sub.subCauseId} className="grid min-w-0 grid-cols-1 gap-2 rounded border border-[var(--border)] p-2 sm:grid-cols-4">
                    <Field label={t.capa_rca_add_sub}><TextInput value={sub.description} onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i !== xi ? x : { ...x, subCauses: x.subCauses.map((y, j) => j === si ? { ...y, description: e.target.value } : y) }) }))} maxLength={1000} /></Field>
                    <Field label={t.capa_rca_validation}>
                      <Select value={sub.validationState} onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i !== xi ? x : { ...x, subCauses: x.subCauses.map((y, j) => j === si ? { ...y, validationState: e.target.value } : y) }) }))}>
                        {FISHBONE_STATES.map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
                      </Select>
                    </Field>
                    <Field label={t.capa_rca_evidence_note}><TextInput value={sub.evidence} onChange={(e) => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i !== xi ? x : { ...x, subCauses: x.subCauses.map((y, j) => j === si ? { ...y, evidence: e.target.value } : y) }) }))} /></Field>
                    <div className="flex items-end"><Button type="button" onClick={() => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i !== xi ? x : { ...x, subCauses: x.subCauses.filter((_, j) => j !== si) }) }))}>{t.capa_src_remove}</Button></div>
                  </div>
                ))}
                <div className="flex flex-wrap gap-2">
                  <Button type="button" onClick={() => patchCategory(ci, (c) => ({ ...c, causes: c.causes.map((x, i) => i !== xi ? x : { ...x, subCauses: [...x.subCauses, { subCauseId: newId(), description: '', validationState: 'Unvalidated', evidence: '' }] }) }))}>{t.capa_rca_add_sub}</Button>
                  {cat.causes.length > 1 ? (
                    <Button type="button" onClick={() => patchCategory(ci, (c) => ({ ...c, causes: c.causes.filter((_, i) => i !== xi) }))}>{t.capa_src_remove}</Button>
                  ) : null}
                </div>
              </div>
            </div>
          ))}
          <div><Button type="button" onClick={() => patchCategory(ci, (c) => ({ ...c, causes: [...c.causes, { causeId: newId(), description: '', validationState: 'Unvalidated', evidence: '', subCauses: [] }] }))}>{t.capa_rca_add_cause}</Button></div>
        </div>
      ))}
    </BuilderFrame>
  );
}

type FaultNode = { nodeId: string; label: string; nodeType: string; gate: string; description: string; evidence: string };
type FaultEdge = { fromNodeId: string; toNodeId: string };

function FaultTreeBuilder({
  orgId, invId, slug, analysis, onSaved, onCancel, titleText,
}: {
  orgId: string; invId: string; slug: string; analysis?: CapaRcaAnalysisView;
  onSaved: () => void; onCancel: () => void; titleText: string;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const existing = parseExisting<{ nodes: { nodeId: string; label: string; nodeType?: string; gate?: string; description?: string; evidenceIds?: string[] }[]; edges: { fromNodeId: string; toNodeId: string }[] }>(analysis);
  const [title, setTitle] = useState(analysis?.title ?? '');
  const [status, setStatus] = useState(analysis?.status ?? 'Active');
  const [nodes, setNodes] = useState<FaultNode[]>(() => {
    if (existing.nodes?.length) return existing.nodes.map((n) => ({
      nodeId: n.nodeId, label: n.label, nodeType: n.nodeType ?? 'BasicEvent',
      gate: n.gate ?? 'None', description: n.description ?? '', evidence: (n.evidenceIds ?? []).join(', '),
    }));
    return [
      { nodeId: newId(), label: '', nodeType: 'TopEvent', gate: 'None', description: '', evidence: '' },
      { nodeId: newId(), label: '', nodeType: 'BasicEvent', gate: 'None', description: '', evidence: '' },
    ];
  });
  const [edges, setEdges] = useState<FaultEdge[]>(() => (existing.edges ?? []).map((e) => ({ fromNodeId: e.fromNodeId, toNodeId: e.toNodeId })));
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  function patchNode(id: string, patch: Partial<FaultNode>) {
    setNodes((prev) => prev.map((n) => n.nodeId === id ? { ...n, ...patch } : n));
  }
  async function save() {
    const data = {
      nodes: nodes.map((n) => ({
        nodeId: n.nodeId, label: n.label.trim(), nodeType: n.nodeType, gate: n.gate,
        description: n.description.trim() || undefined,
        evidenceIds: splitIds(n.evidence),
      })),
      edges: edges.map((e) => ({ fromNodeId: e.fromNodeId, toNodeId: e.toNodeId })),
    };
    await mutation.run(() => saveAnalysis(orgId, invId, slug, 'fault-tree', title.trim(), status, data, analysis), onSaved);
  }
  return (
    <BuilderFrame title={title} methodLabel={titleText} mutation={mutation} onCancel={onCancel}
      onSave={() => void save()} t={t} saveLabel={analysis ? t.capa_rca_update : t.capa_rca_save}>
      <TitleStatus title={title} setTitle={setTitle} status={status} setStatus={setStatus} t={t} />
      <div><Button type="button" onClick={() => setNodes((prev) => [...prev, { nodeId: newId(), label: '', nodeType: 'BasicEvent', gate: 'None', description: '', evidence: '' }])}>{t.capa_rca_add_node}</Button></div>
      {nodes.map((n, i) => (
        <div key={n.nodeId} className="grid min-w-0 grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 sm:grid-cols-2">
          <Field label={`${t.capa_rca_node_label} ${i + 1}`}><TextInput value={n.label} onChange={(e) => patchNode(n.nodeId, { label: e.target.value })} maxLength={200} /></Field>
          <Field label={t.capa_rca_node_type}>
            <Select value={n.nodeType} onChange={(e) => patchNode(n.nodeId, { nodeType: e.target.value, gate: e.target.value === 'BasicEvent' || e.target.value === 'TopEvent' ? 'None' : n.gate === 'None' ? 'And' : n.gate })}>
              {FAULT_NODE_TYPES.map((tpe) => <option key={tpe} value={tpe}>{humanize(tpe)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_rca_gate}>
            <Select value={n.gate} disabled={n.nodeType !== 'Intermediate'}
              onChange={(e) => patchNode(n.nodeId, { gate: e.target.value })}>
              {FAULT_GATES.map((g) => <option key={g} value={g}>{humanize(g)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_rca_evidence_note}><TextInput value={n.evidence} onChange={(e) => patchNode(n.nodeId, { evidence: e.target.value })} /></Field>
          <div className="sm:col-span-2 flex flex-wrap items-end gap-2">
            <div className="min-w-[180px] flex-1">
              <Field label={t.capa_rca_notes}><TextInput value={n.description} onChange={(e) => patchNode(n.nodeId, { description: e.target.value })} maxLength={1000} /></Field>
            </div>
            {nodes.length > 2 ? <Button type="button" onClick={() => { setNodes((prev) => prev.filter((x) => x.nodeId !== n.nodeId)); setEdges((prev) => prev.filter((e) => e.fromNodeId !== n.nodeId && e.toNodeId !== n.nodeId)); }}>{t.capa_src_remove}</Button> : null}
          </div>
        </div>
      ))}
      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
        <div className="mb-2 text-sm font-semibold">{t.capa_rca_edges}</div>
        <div className="flex flex-wrap items-end gap-2">
          <div className="min-w-[160px] flex-1">
            <Field label={t.capa_rca_from}>
              <Select value={from} onChange={(e) => setFrom(e.target.value)}>
                <option value="">—</option>
                {nodes.map((n, i) => <option key={n.nodeId} value={n.nodeId}>{`${i + 1}. ${n.label || humanize(n.nodeType)}`}</option>)}
              </Select>
            </Field>
          </div>
          <div className="min-w-[160px] flex-1">
            <Field label={t.capa_rca_to}>
              <Select value={to} onChange={(e) => setTo(e.target.value)}>
                <option value="">—</option>
                {nodes.map((n, i) => <option key={n.nodeId} value={n.nodeId}>{`${i + 1}. ${n.label || humanize(n.nodeType)}`}</option>)}
              </Select>
            </Field>
          </div>
          <Button type="button" disabled={!from || !to} onClick={() => { if (from && to) setEdges((prev) => [...prev, { fromNodeId: from, toNodeId: to }]); }}>{t.capa_rca_add_edge}</Button>
        </div>
        <ul className="mt-2 flex flex-col gap-1 text-xs">
          {edges.map((e, idx) => (
            <li key={`${e.fromNodeId}-${e.toNodeId}-${idx}`} className="flex flex-wrap items-center justify-between gap-2 rounded border border-[var(--border)] bg-[var(--bg)] p-1.5">
              <span>{nodes.find((n) => n.nodeId === e.fromNodeId)?.label || '—'} → {nodes.find((n) => n.nodeId === e.toNodeId)?.label || '—'}</span>
              <Button type="button" onClick={() => setEdges((prev) => prev.filter((_, j) => j !== idx))}>{t.capa_src_remove}</Button>
            </li>
          ))}
        </ul>
      </div>
    </BuilderFrame>
  );
}

type CauseLink = { linkId: string; fromKind: string; fromRef: string; toKind: string; toRef: string; relationship: string; notes: string; evidence: string };

function CauseEffectBuilder({
  orgId, invId, slug, analysis, onSaved, onCancel, titleText,
}: {
  orgId: string; invId: string; slug: string; analysis?: CapaRcaAnalysisView;
  onSaved: () => void; onCancel: () => void; titleText: string;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const existing = parseExisting<{ links: { linkId: string; fromKind: string; fromRef: string; toKind: string; toRef: string; relationship: string; notes?: string; evidenceIds?: string[] }[] }>(analysis);
  const [title, setTitle] = useState(analysis?.title ?? '');
  const [status, setStatus] = useState(analysis?.status ?? 'Active');
  const [links, setLinks] = useState<CauseLink[]>(() => {
    if (existing.links?.length) return existing.links.map((l) => ({
      linkId: l.linkId, fromKind: l.fromKind, fromRef: l.fromRef, toKind: l.toKind, toRef: l.toRef,
      relationship: l.relationship, notes: l.notes ?? '', evidence: (l.evidenceIds ?? []).join(', '),
    }));
    return [newLink()];
  });
  function newLink(): CauseLink {
    return { linkId: newId(), fromKind: 'ProcessDeviation', fromRef: '', toKind: 'Defect', toRef: '', relationship: 'Explains', notes: '', evidence: '' };
  }
  function patch(id: string, p: Partial<CauseLink>) {
    setLinks((prev) => prev.map((l) => l.linkId === id ? { ...l, ...p } : l));
  }
  async function save() {
    const data = {
      links: links.map((l) => ({
        linkId: l.linkId, fromKind: l.fromKind, fromRef: l.fromRef.trim(),
        toKind: l.toKind, toRef: l.toRef.trim(), relationship: l.relationship,
        notes: l.notes.trim() || undefined, evidenceIds: splitIds(l.evidence),
      })),
    };
    await mutation.run(() => saveAnalysis(orgId, invId, slug, 'cause-effect', title.trim(), status, data, analysis), onSaved);
  }
  return (
    <BuilderFrame title={title} methodLabel={titleText} mutation={mutation} onCancel={onCancel}
      onSave={() => void save()} t={t} saveLabel={analysis ? t.capa_rca_update : t.capa_rca_save}>
      <TitleStatus title={title} setTitle={setTitle} status={status} setStatus={setStatus} t={t} />
      <div><Button type="button" onClick={() => setLinks((prev) => [...prev, newLink()])}>{t.capa_rca_add_link}</Button></div>
      {links.map((l) => (
        <div key={l.linkId} className="grid min-w-0 grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 sm:grid-cols-2">
          <Field label={t.capa_rca_from_kind}>
            <Select value={l.fromKind} onChange={(e) => patch(l.linkId, { fromKind: e.target.value })}>
              {CAUSE_EFFECT_KINDS.map((k) => <option key={k} value={k}>{humanize(k)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_rca_from_ref}><TextInput value={l.fromRef} onChange={(e) => patch(l.linkId, { fromRef: e.target.value })} maxLength={300} /></Field>
          <Field label={t.capa_rca_to_kind}>
            <Select value={l.toKind} onChange={(e) => patch(l.linkId, { toKind: e.target.value })}>
              {CAUSE_EFFECT_KINDS.map((k) => <option key={k} value={k}>{humanize(k)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_rca_to_ref}><TextInput value={l.toRef} onChange={(e) => patch(l.linkId, { toRef: e.target.value })} maxLength={300} /></Field>
          <Field label={t.capa_rca_relationship}>
            <Select value={l.relationship} onChange={(e) => patch(l.linkId, { relationship: e.target.value })}>
              {CAUSE_EFFECT_RELATIONSHIPS.map((r) => <option key={r} value={r}>{humanize(r)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_rca_evidence_note}><TextInput value={l.evidence} onChange={(e) => patch(l.linkId, { evidence: e.target.value })} /></Field>
          <div className="sm:col-span-2">
            <Field label={t.capa_rca_notes}><TextInput value={l.notes} onChange={(e) => patch(l.linkId, { notes: e.target.value })} maxLength={1000} /></Field>
          </div>
          {links.length > 1 ? <div className="sm:col-span-2"><Button type="button" onClick={() => setLinks((prev) => prev.filter((x) => x.linkId !== l.linkId))}>{t.capa_src_remove}</Button></div> : null}
        </div>
      ))}
    </BuilderFrame>
  );
}
