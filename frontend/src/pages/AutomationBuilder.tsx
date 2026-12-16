// Phase 28: Automation Builder workspace. The canvas is a real persisted DAG
// editor (drag nodes, add typed connections); simulation and execution are
// separate server operations. No generated draft can publish or enable itself.

import { useEffect, useRef, useState } from 'react';
import type { PointerEvent as ReactPointerEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { CircleStop, GitBranch, Maximize2, Minus, Play, Plus, Trash, Workflow, Zap } from 'lucide-react';
import { ApiError, api } from '../api/client';
import { useAuth } from '../auth/session';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import { serverText } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';
import {
  BackArrow, Button, ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton,
  StatusText, TextArea, TextInput,
} from '../components/ui';
import { Button as CanvasButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { BlueprintView } from '../components/automation/BlueprintView';
import { categoryLabel, eventCopy } from '../notifications';

export interface GraphNode {
  id: string;
  type: string;
  key?: string | null;
  config: Record<string, string>;
  x: number;
  y: number;
}
export interface GraphEdge { id: string; from: string; to: string; label?: string | null }
export interface Graph { nodes: GraphNode[]; edges: GraphEdge[] }
interface ValidationIssue { code: string; severity: string; message: string; nodeId?: string | null }
interface ValidationResult {
  valid: boolean; issues: ValidationIssue[]; riskLevel: number;
  approvalRequired: boolean; permissions: string[];
}
interface SimulationStep {
  nodeId: string; nodeType: string; key?: string | null;
  status: string; summary?: string | null;
}
interface SimulationResult {
  valid: boolean; triggerEvent: string; steps: SimulationStep[];
  warnings: string[]; method: string; sideEffects: boolean;
}
interface VersionView {
  versionId: string; versionNumber: number; triggerKey: string; status: string;
  validationJson?: string | null; simulationJson?: string | null;
  changeSummary?: string | null; createdByMembershipId: string;
  createdAtUtc: string; submittedAtUtc?: string | null;
  decidedByMembershipId?: string | null; decidedAtUtc?: string | null;
  publishedAtUtc?: string | null; rowVersion: string;
}
interface DefinitionView {
  automationId: string; name: string; description: string; category: string;
  branchId?: string | null; activation: string; publishedVersionId?: string | null;
  createdByMembershipId: string; createdAtUtc: string; updatedAtUtc: string; rowVersion: string;
}
interface Detail {
  definition: DefinitionView; currentDraft?: VersionView | null;
  versions: VersionView[]; graph?: Graph | null; riskLevel: number; permissions: string[];
}
interface ExecutionSummary {
  executionId: string; automationId: string; versionId: string; triggerKey: string;
  triggerKind: string; status: string; initiatingMembershipId: string;
  startedAtUtc: string; completedAtUtc?: string | null;
  errorCategory?: string | null; errorMessage?: string | null;
  cancelRequestedAtUtc?: string | null;
}
interface NodeExecutionView {
  nodeExecutionId: string; nodeId: string; nodeType: string; nodeKey?: string | null;
  status: string; attempt: number; inputJson?: string | null; outputJson?: string | null;
  errorCategory?: string | null; errorMessage?: string | null;
  startedAtUtc: string; completedAtUtc?: string | null;
}
interface ExecutionDetail { execution: ExecutionSummary; nodes: NodeExecutionView[]; inputJson: string }
export interface TriggerDef {
  key: string; name: string; description: string; kind: string;
  eventAction?: string | null; requiredPermission: string; fields: string[];
}
export interface ActionDef {
  key: string; name: string; description: string; riskLevel: number;
  requiredPermission: string; idempotent: boolean; retryAllowed: boolean;
  requiresApproval: boolean; fields: string[];
}
interface Catalog {
  triggers: TriggerDef[]; actions: ActionDef[]; templates: TemplateDef[]; engine: string;
  generativeAi: boolean; aiProvider: string;
}
export interface TemplateDef {
  key: string; name: string; description: string; category: string; triggerKey: string;
  approvalRequired: boolean; requiredFields: string[]; safetyNote: string; graph: Graph;
  // Stable catalogue keys; the English fields above are the fallback for older APIs.
  nameCode?: string | null; descriptionCode?: string | null;
  safetyNoteCode?: string | null; categoryCode?: string | null;
}

interface Member { membershipId: string; userName: string; email: string; status: string }

function tr(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function statusTone(status: string): 'ok' | 'warn' | 'info' | 'err' | 'mute' {
  // DESIGN.md §2.1: --err is reserved for failed/rejected, --ok for settled
  // outcomes, --info for neutral in-flight state, --mute for inactive.
  if (status === 'Succeeded' || status === 'Approved' || status === 'Published' || status === 'Completed') return 'ok';
  if (status === 'Failed' || status === 'Rejected') return 'err';
  if (status === 'Running' || status === 'InReview' || status === 'Submitted' || status === 'Pending' || status === 'Enabled') return 'info';
  if (status === 'Waiting' || status === 'Partial') return 'warn';
  return 'mute';
}

/** Localized node type. The canvas chip and the accessible name both use it —
 *  the raw enum (`trigger`, `condition`, …) is machine vocabulary. */
export function nodeTypeLabel(t: Dict, type: string): string {  if (type === 'trigger') return t.autoTriggerNode;
  if (type === 'condition') return t.autoConditionNode;
  if (type === 'action') return t.autoActionNode;
  return t.autoEndNode;
}

export function triggerLabel(t: Dict, key: string): string {
  return tr(t, `autoTrig_${key.replaceAll('.', '_')}`) !== `autoTrig_${key.replaceAll('.', '_')}`
    ? tr(t, `autoTrig_${key.replaceAll('.', '_')}`) : key;
}
export function actionLabel(t: Dict, key?: string | null): string {
  if (!key) return '';
  const k = `autoAct_${key.replaceAll('.', '_')}`;
  return tr(t, k) === k ? key : tr(t, k);
}

/** Template catalogue copy: localized by stable key, English payload as fallback. */
export function templateLabel(t: Dict, tpl: TemplateDef): string {
  return serverText(t, tpl.nameCode, tpl.name);
}
export function templateDescription(t: Dict, tpl: TemplateDef): string {
  return serverText(t, tpl.descriptionCode, tpl.description);
}
export function templateSafetyNote(t: Dict, tpl: TemplateDef): string {
  return serverText(t, tpl.safetyNoteCode, tpl.safetyNote);
}
export function templateCategory(t: Dict, tpl: TemplateDef): string {
  return serverText(t, tpl.categoryCode, tpl.category);
}

// Validation issues arrive with a stable machine code plus English server
// text. The screen shows the code mapped to localized copy; unknown codes fall
// back to a generic sentence rather than leaking English. Node ids are shown
// as the localized node kind, never as `action-...` machine ids.
const ISSUE_KEYS: Record<string, string> = {
  'trigger.unknown': 'autoIssueTriggerUnknown',
  'graph.empty': 'autoIssueGraphEmpty',
  'graph.nodes': 'autoIssueGraphLimit',
  'graph.edges': 'autoIssueGraphLimit',
  'node.id': 'autoIssueNodeIdentity',
  'node.type': 'autoIssueNodeType',
  'action.unknown': 'autoIssueActionUnknown',
  'action.input': 'autoIssueActionInput',
  'notification.event': 'autoIssueNotificationEvent',
  'notification.category': 'autoIssueNotificationCategory',
  'condition.field': 'autoIssueConditionField',
  'condition.operator': 'autoIssueConditionOperator',
  'trigger.mismatch': 'autoIssueTriggerMismatch',
  'trigger.count': 'autoIssueTriggerCount',
  'action.missing': 'autoIssueActionMissing',
  'end.missing': 'autoIssueEndMissing',
  'edge.missing': 'autoIssueEdgeMissing',
  'edge.self': 'autoIssueEdgeSelf',
  'condition.branches': 'autoIssueConditionBranches',
  'node.deadend': 'autoIssueDeadEnd',
  'node.unreachable': 'autoIssueUnreachable',
  'graph.cycle': 'autoIssueCycle',
  'graph.self-trigger': 'autoIssueSelfTrigger',
  'schedule.time': 'autoIssueScheduleTime',
  'schedule.timezone': 'autoIssueScheduleTimezone',
};

const FIELD_LABEL_KEYS: Record<string, string> = {
  recipientMembershipId: 'autoRecipient',
  eventType: 'autoEventType',
  category: 'autoNotifCategory',
  caseId: 'autoCaseId',
  title: 'autoTaskTitle',
  priority: 'autoPriority',
  assigneeMembershipId: 'autoAssignee',
  notes: 'autoNotes',
};

function issueFieldLabel(t: Dict, message: string): string {
  const match = /requires '([^']+)'/.exec(message);
  if (!match) return '';
  return tr(t, FIELD_LABEL_KEYS[match[1]] ?? 'autoIssueFieldValue');
}

function validationIssueText(t: Dict, issue: ValidationIssue): string {
  const key = ISSUE_KEYS[issue.code];
  if (!key) return t.autoIssueGeneric;
  const text = tr(t, key);
  if (issue.code !== 'action.input') return text;
  return text.replace('{0}', issueFieldLabel(t, issue.message));
}

function validationNodeLabel(t: Dict, nodeId: string): string | null {
  if (nodeId.startsWith('action')) return t.autoActionNode;
  if (nodeId.startsWith('condition')) return t.autoConditionNode;
  if (nodeId.startsWith('trigger')) return t.autoTriggerNode;
  if (nodeId.startsWith('end')) return t.autoEndNode;
  return null;
}

function newNode(type: string, index: number): GraphNode {
  const id = type === 'end' ? 'end' : `${type}-${Date.now().toString(36)}-${index}`;
  const config: Record<string, string> = {};
  if (type === 'condition') {
    config.field = 'event.action'; config.operator = 'equals'; config.value = 'case.created';
  }
  if (type === 'action') {
    config.actionKey = 'notification.send';
    config.eventType = 'review-requested';
    config.category = 'production';
  }
  return { id, type, key: type === 'action' ? config.actionKey : null, config,
    x: 24 + (index % 3) * 200, y: 80 + Math.floor(index / 3) * 150 };
}

function defaultGraph(triggerKey: string): Graph {
  const triggerConfig: Record<string, string> = { triggerKey };
  if (triggerKey.startsWith('schedule')) {
    triggerConfig.time = '09:00';
    triggerConfig.timezone = 'UTC';
    if (triggerKey === 'schedule.weekly') triggerConfig.weekday = '1';
  }
  const trigger: GraphNode = {
    id: 'trigger', type: 'trigger', key: triggerKey,
    config: triggerConfig, x: 24, y: 140,
  };
  const action = newNode('action', 0);
  action.x = 224; action.y = 140;
  const end = newNode('end', 1);
  end.x = 424; end.y = 140;
  return { nodes: [trigger, action, end],
    edges: [{ id: 'e1', from: 'trigger', to: action.id },
      { id: 'e2', from: action.id, to: 'end' }] };
}

// Canvas presentation: every node type carries a stable icon + accent so the
// graph reads at a glance without adding another legend.
export const NODE_META: Record<string, {
  icon: typeof Zap; chip: string; border: string; port: string;
}> = {
  trigger: {
    icon: Zap,
    chip: 'bg-[var(--ok-soft)] text-[var(--ok)]',
    border: 'border-s-[3px] border-s-[var(--ok)]',
    port: 'bg-[var(--ok)]',
  },
  condition: {
    icon: GitBranch,
    chip: 'bg-[var(--info-soft)] text-[var(--info)]',
    border: 'border-s-[3px] border-s-[var(--info)]',
    port: 'bg-[var(--info)]',
  },
  action: {
    icon: Play,
    chip: 'bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]',
    border: 'border-s-[3px] border-s-[var(--accent)]',
    port: 'bg-[var(--accent)]',
  },
  end: {
    icon: CircleStop,
    chip: 'bg-[var(--surface-2)] st-mute',
    border: 'border-s-[3px] border-s-[var(--border-strong)]',
    port: 'bg-[var(--border-strong)]',
  },
};

export const NODE_W = 170;
export const NODE_H = 76;

export function edgePath(a: GraphNode, b: GraphNode): { d: string; mx: number; my: number } {
  const x1 = a.x + NODE_W;
  const y1 = a.y + NODE_H / 2;
  const x2 = b.x;
  const y2 = b.y + NODE_H / 2;
  const bend = Math.max(40, Math.abs(x2 - x1) * 0.45);
  const d = `M ${x1} ${y1} C ${x1 + bend} ${y1}, ${x2 - bend} ${y2}, ${x2} ${y2}`;
  return { d, mx: (x1 + x2) / 2, my: (y1 + y2) / 2 };
}

export function AutomationsPage() {
  const { orgId } = useParams();
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [category, setCategory] = useState('Administration');
  const [triggerKey, setTriggerKey] = useState('manual.start');
  const [prompt, setPrompt] = useState('');
  const [creating, setCreating] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [templateKey, setTemplateKey] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const catalog = useApi<Catalog>(`/orgs/${orgId}/automation-catalog`);
  const list = useApi<DefinitionView[]>(`/orgs/${orgId}/automations`);
  // Generate is a server-enforced automation.manage operation; the button
  // stays disabled without it so the denial is visible before the call.
  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const scopeDenied = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const canGenerate = effPerms.data
    ? effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === 'automation.manage')
    : !scopeDenied;

  async function useTemplate(template: TemplateDef) {
    setTemplateKey(template.key); setError(null);
    try {
      const created = await api<Detail>(`/orgs/${orgId}/automations`, {
        method: 'POST',
        body: JSON.stringify({
          name: templateLabel(t, template), description: templateDescription(t, template),
          category: template.category, branchId: null,
          triggerKey: template.triggerKey, graph: template.graph,
        }),
      });
      navigate(`/org/${orgId}/automations/${created.definition.automationId}`);
    } catch (cause) { setError(cause); } finally { setTemplateKey(null); }
  }

  async function createBlank() {
    setError(null);
    try {
      const created = await api<Detail>(`/orgs/${orgId}/automations`, {
        method: 'POST',
        body: JSON.stringify({
          name: name.trim() || t.autoUntitled,
          description, category, branchId: null, triggerKey,
          graph: defaultGraph(triggerKey),
        }),
      });
      navigate(`/org/${orgId}/automations/${created.definition.automationId}`);
    } catch (cause) { setError(cause); }
  }

  async function generate() {
    setGenerating(true); setError(null);
    try {
      const draft = await api<{
        name: string; description: string; triggerKey: string; graph: Graph;
        missingInformation: string[]; warnings: string[];
        provider: string; generative: boolean; explanation: string;
      }>(`/orgs/${orgId}/automations/ai/draft`, {
        method: 'POST', body: JSON.stringify({ prompt }),
      });
      const created = await api<Detail>(`/orgs/${orgId}/automations`, {
        method: 'POST',
        body: JSON.stringify({
          name: draft.name, description: draft.description || prompt,
          category, branchId: null, triggerKey: draft.triggerKey, graph: draft.graph,
        }),
      });
      navigate(`/org/${orgId}/automations/${created.definition.automationId}`);
    } catch (cause) { setError(cause); } finally { setGenerating(false); }
  }

  const items = list.data ?? [];
  return (
    <Page title={t.autoTitle} eyebrow={t.autoEyebrow} description={t.autoHint}>
      <div className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs st-mute">
        <strong>{t.autoReadOnly}</strong> {t.autoProviderNone}
      </div>
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.autoCreateBlank} hint={t.autoBlankHint}>
          <div className="flex flex-col gap-2">
            <Field label={t.autoName}><TextInput value={name} maxLength={160} onChange={(e) => setName(e.target.value)} /></Field>
            <Field label={t.autoDesc}><TextArea value={description} maxLength={2000} onChange={(e) => setDescription(e.target.value)} /></Field>
            <Field label={t.autoCategory}><TextInput value={category} maxLength={64} onChange={(e) => setCategory(e.target.value)} /></Field>
            <Field label={t.autoTrigger}>
              <Select value={triggerKey} onChange={(e) => setTriggerKey(e.target.value)}>
                {(catalog.data?.triggers ?? []).map((x) => <option key={x.key} value={x.key}>{triggerLabel(t, x.key)}</option>)}
              </Select>
            </Field>
            <Button type="button" disabled={creating} onClick={() => { setCreating(true); void createBlank().finally(() => setCreating(false)); }}>
              {t.autoCreate}
            </Button>
          </div>
        </Section>

        <Section title={t.autoAiTitle} hint={t.autoAiHint}>
          <div className="flex flex-col gap-2">
            <Field label={t.autoPrompt}>
              <TextArea value={prompt} maxLength={1000} onChange={(e) => setPrompt(e.target.value)}
                placeholder={t.autoPromptPh} />
            </Field>
            <p className="text-xs st-mute">{t.autoDeterministic}</p>
            <p className="text-xs st-mute">{t.autoAiApproveNote}</p>
            {!canGenerate ? <p className="text-xs st-mute">{t.autoGenerateNoPerm}</p> : null}
            <Button type="button" disabled={generating || prompt.trim().length < 10 || !canGenerate} onClick={() => void generate()}>
              {generating ? t.autoGenerating : t.autoGenerate}
            </Button>
          </div>
        </Section>
      </div>

      <div className="mt-4">
        <Section title={t.autoTemplates} hint={t.autoTemplateHint}>
          {catalog.loading && !catalog.data ? <Skeleton lines={2} /> : catalog.error && !catalog.data ? (
            <ErrorBox error={catalog.error} onRetry={catalog.refresh} />
          ) : (catalog.data?.templates ?? []).length === 0 ? <Empty>{t.autoNoTemplates}</Empty> : (
            <div className="grid gap-2 md:grid-cols-2 xl:grid-cols-4">
              {(catalog.data?.templates ?? []).map((tpl) => {
                return (
                <div key={tpl.key} className="group flex flex-col rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]">
                  <div className="flex flex-wrap items-start justify-between gap-1.5">
                    <span className="inline-flex items-center gap-1 rounded-full bg-[var(--surface-2)] px-2 py-0.5 text-[0.62rem] font-bold st-mute">
                      <Workflow className="size-3" aria-hidden />
                      {templateCategory(t, tpl)}
                    </span>
                    {tpl.approvalRequired ? <Pill tone="warn">{t.autoApprovalRequired}</Pill> : null}
                  </div>
                  <p className="mt-2 text-sm font-semibold leading-snug">{templateLabel(t, tpl)}</p>
                  <p className="mt-1 flex-1 text-xs st-mute">{templateDescription(t, tpl)}</p>
                  <p className="mt-2 font-mono text-[0.68rem] st-faint" dir="ltr">{triggerLabel(t, tpl.triggerKey)}</p>
                  <p className="mt-1 border-s-2 border-[var(--border)] ps-2 text-[0.68rem] st-faint">{templateSafetyNote(t, tpl)}</p>
                  <div className="mt-3">
                    <Button type="button" disabled={templateKey !== null}
                      onClick={() => void useTemplate(tpl)}>
                      {templateKey === tpl.key ? t.autoCreating : t.autoUseTemplate}
                    </Button>
                  </div>
                </div>
                );
              })}
            </div>
          )}
        </Section>
      </div>

      <div className="mt-4">
        <Section title={t.autoList} hint={t.autoListHint}>
          {list.loading && !list.data ? <Skeleton lines={4} /> : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : items.length === 0 ? (
            <Empty>{t.autoEmpty}</Empty>
          ) : (
            <div className="grid gap-2 md:grid-cols-2 xl:grid-cols-3">
              {items.map((a) => (
                <Link key={a.automationId} to={`/org/${orgId}/automations/${a.automationId}`}
                  className="group rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]">
                  <div className="flex items-start justify-between gap-2">
                    <p className="text-sm font-semibold leading-snug group-hover:text-[var(--accent-ink)] dark:group-hover:text-[var(--accent)]">{a.name}</p>
                    <Pill tone={statusTone(a.activation)}><StatusText code={a.activation} /></Pill>
                  </div>
                  <p className="mt-1 line-clamp-2 text-xs st-mute">{a.description}</p>
                  <p className="mt-2 flex flex-wrap items-center gap-x-2 gap-y-1 text-[0.68rem] st-faint">
                    <span className="rounded-full bg-[var(--surface-2)] px-1.5 py-0.5">{a.category}</span>
                    <span>{formatDateTime(a.updatedAtUtc, lang)}</span>
                  </p>
                </Link>
              ))}
            </div>
          )}
        </Section>
      </div>
    </Page>
  );
}

export function AutomationBuilderPage() {
  const { orgId, automationId } = useParams();
  const { t, lang } = useLang();
  const detail = useApi<Detail>(`/orgs/${orgId}/automations/${automationId}`);
  const catalog = useApi<Catalog>(`/orgs/${orgId}/automation-catalog`);
  const members = useApi<Member[]>(`/orgs/${orgId}/members`);
  const executions = useApi<ExecutionSummary[]>(`/orgs/${orgId}/automations/${automationId}/executions`);
  const [graph, setGraph] = useState<Graph | null>(null);
  const [selected, setSelected] = useState<string | null>(null);
  const [dirty, setDirty] = useState(false);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [validation, setValidation] = useState<ValidationResult | null>(null);
  const [simulation, setSimulation] = useState<SimulationResult | null>(null);
  const [runDetail, setRunDetail] = useState<ExecutionDetail | null>(null);
  const [eventAction, setEventAction] = useState('case.created');
  const [resourceId, setResourceId] = useState('');
  const [changeNote, setChangeNote] = useState('');
  const [reviewNote, setReviewNote] = useState('');
  const [pendingConfirm, setPendingConfirm] = useState<string | null>(null);
  const [edgeFrom, setEdgeFrom] = useState('');
  const [edgeTo, setEdgeTo] = useState('');
  const [edgeLabel, setEdgeLabel] = useState('');
  const [view, setView] = useState<'canvas' | 'blueprint'>('canvas');
  const [drag, setDrag] = useState<{ id: string; dx: number; dy: number } | null>(null);
  const [camera, setCamera] = useState({ x: 0, y: 0, k: 1 });
  const canvasRef = useRef<HTMLDivElement>(null);
  const panRef = useRef<{ px: number; py: number; ox: number; oy: number } | null>(null);
  const pinchRef = useRef<{ dist: number; k: number } | null>(null);
  const pointersRef = useRef(new Map<number, { x: number; y: number }>());
  const fittedRef = useRef(false);

  const clampK = (k: number) => Math.min(2.5, Math.max(0.3, k));

  /** Zoom about a point in viewport coordinates, so pinch/wheel keep the
   * content under the fingers/cursor. */
  function zoomAt(factor: number, cx: number, cy: number) {
    setCamera((c) => {
      const k = clampK(c.k * factor);
      const ratio = k / c.k;
      return { k, x: cx - (cx - c.x) * ratio, y: cy - (cy - c.y) * ratio };
    });
  }

  /** Fit every node into the viewport with padding; used on mount and by the
   * "fit" control. Never zooms past 1 so text stays readable. */
  function fitToView() {
    const el = canvasRef.current;
    if (!el || !graph || graph.nodes.length === 0) return;
    const w = el.clientWidth;
    const h = el.clientHeight;
    const xs = graph.nodes.map((n) => n.x);
    const ys = graph.nodes.map((n) => n.y);
    const minX = Math.min(...xs);
    const minY = Math.min(...ys);
    const bw = Math.max(...xs) + NODE_W - minX;
    const bh = Math.max(...ys) + 96 - minY;
    const k = clampK(Math.min(1, (w - 28) / bw, (h - 28) / bh));
    setCamera({ k, x: (w - bw * k) / 2 - minX * k, y: (h - bh * k) / 2 - minY * k });
  }

  useEffect(() => {
    if (graph && !fittedRef.current) {
      fittedRef.current = true;
      // Wait for the container to be laid out before measuring.
      requestAnimationFrame(() => fitToView());
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [graph]);

  useEffect(() => {
    const el = canvasRef.current;
    if (!el) return;
    const onWheel = (event: WheelEvent) => {
      event.preventDefault();
      const rect = el.getBoundingClientRect();
      zoomAt(event.deltaY < 0 ? 1.12 : 0.89, event.clientX - rect.left, event.clientY - rect.top);
    };
    el.addEventListener('wheel', onWheel, { passive: false });
    return () => el.removeEventListener('wheel', onWheel);
  }, []);

  function canvasPointerDown(e: ReactPointerEvent) {
    const target = e.target as HTMLElement;
    if (target.closest('button, a, input, select, textarea')) return;
    const el = canvasRef.current;
    if (!el) return;
    el.setPointerCapture(e.pointerId);
    pointersRef.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pointersRef.current.size === 2) {
      const [a, b] = [...pointersRef.current.values()];
      pinchRef.current = { dist: Math.hypot(a.x - b.x, a.y - b.y), k: camera.k };
      panRef.current = null;
      return;
    }
    panRef.current = { px: e.clientX, py: e.clientY, ox: camera.x, oy: camera.y };
  }

  function canvasPointerMove(e: ReactPointerEvent) {
    if (pointersRef.current.has(e.pointerId)) {
      pointersRef.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
    }
    if (pointersRef.current.size === 2 && pinchRef.current) {
      const [a, b] = [...pointersRef.current.values()];
      const dist = Math.hypot(a.x - b.x, a.y - b.y);
      if (dist > 0) {
        const el = canvasRef.current;
        const rect = el?.getBoundingClientRect();
        const cx = rect ? (a.x + b.x) / 2 - rect.left : 0;
        const cy = rect ? (a.y + b.y) / 2 - rect.top : 0;
        const next = clampK(pinchRef.current.k * (dist / pinchRef.current.dist));
        setCamera((c) => {
          const ratio = next / c.k;
          return { k: next, x: cx - (cx - c.x) * ratio, y: cy - (cy - c.y) * ratio };
        });
      }
      return;
    }
    if (panRef.current) {
      setCamera((c) => ({ ...c, x: panRef.current!.ox + (e.clientX - panRef.current!.px), y: panRef.current!.oy + (e.clientY - panRef.current!.py) }));
    }
  }

  function canvasPointerUp(e: ReactPointerEvent) {
    pointersRef.current.delete(e.pointerId);
    if (pointersRef.current.size < 2) pinchRef.current = null;
    if (pointersRef.current.size === 0) panRef.current = null;
  }

  function startDrag(e: ReactPointerEvent, n: GraphNode) {
    e.preventDefault(); e.stopPropagation();
    const rect = canvasRef.current?.getBoundingClientRect();
    if (!rect) return;
    setSelected(n.id);
    // Pointer position -> canvas coordinates through the current camera.
    setDrag({
      id: n.id,
      dx: (e.clientX - rect.left - camera.x) / camera.k - n.x,
      dy: (e.clientY - rect.top - camera.y) / camera.k - n.y,
    });
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  }
  function moveDrag(e: ReactPointerEvent) {
    if (!drag || !graph) return;
    const rect = canvasRef.current?.getBoundingClientRect();
    if (!rect) return;
    const x = Math.max(0, Math.min(2400, (e.clientX - rect.left - camera.x) / camera.k - drag.dx));
    const y = Math.max(0, Math.min(1800, (e.clientY - rect.top - camera.y) / camera.k - drag.dy));
    mutateGraph({ ...graph, nodes: graph.nodes.map((n) => n.id === drag.id ? { ...n, x, y } : n) });
  }

  useEffect(() => {
    if (detail.data?.graph && !dirty) {
      setGraph(detail.data.graph);
      if (!selected && detail.data.graph.nodes.length > 0) setSelected(detail.data.graph.nodes[0].id);
    }
  }, [detail.data, dirty, selected]);

  const current = detail.data;
  const draft = current?.currentDraft;
  const latestVersion = current?.versions?.[0];
  const node = graph?.nodes.find((n) => n.id === selected) ?? null;
  const actionDefs = catalog.data?.actions ?? [];
  const triggerDefs = catalog.data?.triggers ?? [];
  const memberList = (members.data ?? []).filter((m) => m.status === 'Active');

  function mutateGraph(next: Graph, markDirty = true) {
    setGraph(next); setDirty(markDirty); setValidation(null); setSimulation(null);
  }
  function updateConfig(id: string, key: string, value: string) {
    if (!graph) return;
    mutateGraph({ ...graph, nodes: graph.nodes.map((n) => n.id === id
      ? { ...n, config: { ...n.config, [key]: value }, key: n.type === 'action' && key === 'actionKey' ? value : n.key }
      : n) });
  }
  function addNode(type: string) {
    if (!graph) return;
    if (type === 'trigger' && graph.nodes.some((n) => n.type === 'trigger')) return;
    if (type === 'end' && graph.nodes.some((n) => n.type === 'end')) return;
    const node = newNode(type, graph.nodes.length);
    mutateGraph({ ...graph, nodes: [...graph.nodes, node] });
    setSelected(node.id);
  }
  function deleteSelected() {
    if (!graph || !selected) return;
    if (selected === 'trigger') return;
    mutateGraph({
      nodes: graph.nodes.filter((n) => n.id !== selected),
      edges: graph.edges.filter((e) => e.from !== selected && e.to !== selected),
    });
    setSelected(null);
  }
  function loadBlueprintGraph(next: Graph) {
    if (!graph) return;
    mutateGraph({
      nodes: next.nodes.map((n) => ({ ...n, config: { ...n.config } })),
      edges: next.edges.map((e) => ({ ...e })),
    });
    setSelected(next.nodes[0] ? next.nodes[0].id : null);
  }
  function addEdge(from: string, to: string, label: string) {
    if (!graph || !from || !to || from === to) return;
    if (graph.edges.some((e) => e.from === from && e.to === to && (e.label ?? '') === label)) return;
    mutateGraph({ ...graph, edges: [...graph.edges,
      { id: `e-${Date.now().toString(36)}`, from, to, label: label || null }] });
  }
  function removeEdge(id: string) {
    if (!graph) return;
    mutateGraph({ ...graph, edges: graph.edges.filter((e) => e.id !== id) });
  }
  async function saveDraft() {
    if (!graph) return;
    setBusy('save'); setError(null);
    try {
      await api<Detail>(`/orgs/${orgId}/automations/${automationId}/draft`, {
        method: 'PATCH',
        body: JSON.stringify({ graph, changeSummary: changeNote || 'Draft updated',
          expectedRowVersion: draft?.rowVersion ?? null }),
      });
      setDirty(false); setChangeNote(''); detail.refresh();
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }
  async function validate() {
    // The endpoint validates the SAVED draft, so a stale verdict must never
    // survive a re-run: clear first, then replace with the fresh result.
    setValidation(null);
    setBusy('validate'); setError(null);
    try { setValidation(await api<ValidationResult>(`/orgs/${orgId}/automations/${automationId}/validate`, { method: 'POST' })); }
    catch (cause) { setError(cause); } finally { setBusy(null); }
  }
  async function simulate() {
    setSimulation(null);
    setBusy('simulate'); setError(null);
    try {
      setSimulation(await api<SimulationResult>(`/orgs/${orgId}/automations/${automationId}/simulate`, {
        method: 'POST',
        body: JSON.stringify({ eventAction, resourceId: resourceId || null, detail: 'simulation', fixtureText: null }),
      }));
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }
  async function governance(action: string) {
    setBusy(action); setError(null); setPendingConfirm(null);
    try {
      if (action === 'submit') await api(`/orgs/${orgId}/automations/${automationId}/submit`, { method: 'POST' });
      else if (action === 'approve' || action === 'reject') {
        if (!latestVersion) return;
        await api(`/orgs/${orgId}/automations/${automationId}/versions/${latestVersion.versionId}/decision`, {
          method: 'POST', body: JSON.stringify({ decision: action === 'approve' ? 'Approve' : 'Reject', note: reviewNote || null }),
        });
      } else if (action === 'publish') {
        if (!latestVersion) return;
        await api(`/orgs/${orgId}/automations/${automationId}/versions/${latestVersion.versionId}/publish`, { method: 'POST' });
      } else if (action === 'execute') {
        await api(`/orgs/${orgId}/automations/${automationId}/execute`, {
          method: 'POST', body: JSON.stringify({ resourceId: resourceId || null, eventAction: null, detail: 'manual run' }),
        });
      } else {
        await api(`/orgs/${orgId}/automations/${automationId}/${action}`, { method: 'POST' });
      }
      detail.refresh(); executions.refresh(); setRunDetail(null);
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }
  function requestGovernance(action: string) {
    if ((action === 'retire' || action === 'disable' || action === 'publish') && pendingConfirm !== action) {
      setPendingConfirm(action);
      return;
    }
    void governance(action);
  }
  async function openRun(id: string) {
    // Never leave the previous run's nodes on screen while a new one loads.
    setRunDetail(null);
    try { setRunDetail(await api<ExecutionDetail>(`/orgs/${orgId}/automation-executions/${id}`)); }
    catch (cause) { setError(cause); }
  }
  async function cancelRun(id: string) {
    setBusy(`cancel:${id}`); setError(null);
    try {
      setRunDetail(await api<ExecutionDetail>(`/orgs/${orgId}/automation-executions/${id}/cancel`, { method: 'POST' }));
      executions.refresh();
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }

  if (detail.loading && !current) return <Page title={t.autoTitle}><Skeleton lines={8} /></Page>;
  if (!current) return <Page title={t.autoTitle}><ErrorBox error={detail.error} onRetry={detail.refresh} /></Page>;

  return (
    <Page
      title={current.definition.name}
      eyebrow={t.autoBuilder}
      description={current.definition.description}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={statusTone(current.definition.activation)}><StatusText code={current.definition.activation} /></Pill>
          {latestVersion ? (
            <Pill tone={statusTone(latestVersion.status)}><StatusText code={latestVersion.status} /></Pill>
          ) : null}
          <span className="text-xs st-mute">{dirty ? t.autoUnsaved : t.autoSaved}</span>
        </div>
      }
    >
      <div className="mb-3 flex flex-wrap items-center gap-1.5 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-1.5 shadow-[var(--shadow-1)]">
        <Link className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-sm font-semibold st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]" to={`/org/${orgId}/automations`}>
          <BackArrow />
          {t.autoBack}
        </Link>
        <span aria-hidden className="mx-0.5 h-6 w-px bg-[var(--border)]" />
        {/* One primary action, the two checks, then only the transitions the
            current status allows. Destructive lifecycle steps stay behind a
            disclosure so a phone screen is not a wall of buttons. */}
        <Button type="button" disabled={busy !== null || !graph} onClick={() => void saveDraft()}>{t.autoSave}</Button>
        <SecondaryButton type="button" disabled={busy !== null || dirty} onClick={() => void validate()}>{t.autoValidate}</SecondaryButton>
        <SecondaryButton type="button" disabled={busy !== null || dirty} onClick={() => void simulate()}>{t.autoSimulate}</SecondaryButton>
        {['Draft', 'Rejected'].includes(latestVersion?.status ?? '') ? (
          <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('submit')}>{t.autoSubmit}</SecondaryButton>
        ) : null}
        {latestVersion?.status === 'InReview' ? (
          <>
            <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('approve')}>{t.autoApprove}</SecondaryButton>
            <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('reject')}>{t.autoReject}</SecondaryButton>
          </>
        ) : null}
        {latestVersion?.status === 'Approved' ? (
          <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('publish')}>{t.autoPublish}</SecondaryButton>
        ) : null}
        {current.definition.activation !== 'Enabled' && current.definition.activation !== 'Retired' ? (
          <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('enable')}>{t.autoEnable}</SecondaryButton>
        ) : null}
        {current.definition.activation === 'Enabled' ? (
          <>
            <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('pause')}>{t.autoPause}</SecondaryButton>
            <SecondaryButton type="button" disabled={busy !== null} onClick={() => void governance('execute')}>{t.autoExecute}</SecondaryButton>
          </>
        ) : null}
        <details className="relative">
          <summary className="inline-flex min-h-[44px] cursor-pointer list-none items-center rounded-[var(--r-sm)] px-3 text-sm font-semibold st-mute hover:text-[var(--ink)] [&::-webkit-details-marker]:hidden">
            {t.autoMore}
          </summary>
          <div className="absolute end-0 top-full z-30 mt-1 flex w-52 flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-2)]">
            <button type="button" disabled={busy !== null || current.definition.activation === 'Retired'} onClick={() => requestGovernance('disable')}
              className="flex min-h-[44px] items-center rounded-[var(--r-sm)] px-3 text-sm font-medium hover:bg-[var(--bg)] disabled:opacity-50">
              {t.autoDisable}
            </button>
            <button type="button" disabled={busy !== null || current.definition.activation === 'Retired'} onClick={() => requestGovernance('retire')}
              className="flex min-h-[44px] items-center rounded-[var(--r-sm)] px-3 text-sm font-medium st-err hover:bg-[var(--err-soft)] disabled:opacity-50">
              {t.autoRetire}
            </button>
          </div>
        </details>
      </div>
      {/* Validation and simulation read the SAVED draft on the server, so a
          dirty canvas means the verdict would describe a different graph. */}
      {dirty ? <p className="mb-3 text-xs leading-6 st-warn">{t.autoSaveFirst}</p> : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {detail.error && current ? (
        <p role="status" className="mb-3 rounded-[var(--r-md)] border border-[var(--warn)]/25 bg-[var(--warn-soft)] px-3 py-2 text-xs leading-6 st-warn">
          {t.autoStale}
        </p>
      ) : null}
      {pendingConfirm ? (
        <ConfirmDialog
          title={pendingConfirm === 'retire' ? t.autoRetire : pendingConfirm === 'publish' ? t.autoPublish : t.autoDisable}
          body={pendingConfirm === 'publish' ? t.autoPublishConfirm : current.definition.name}
          confirmLabel={pendingConfirm === 'retire' ? t.autoRetire : pendingConfirm === 'publish' ? t.autoPublish : t.autoDisable}
          cancelLabel={t.cancel}
          busy={busy !== null}
          onConfirm={() => void governance(pendingConfirm)}
          onCancel={() => setPendingConfirm(null)}
        />
      ) : null}

      <div className="grid gap-3 xl:grid-cols-[minmax(0,1fr)_320px]">
        <div className="flex min-w-0 flex-col gap-3">
        <div role="group" aria-label={t.autoBpViewLabel} data-testid="auto-view-toggle" className="flex w-fit items-center gap-1 rounded-full border border-[var(--border)] bg-[var(--surface)] p-1">
          {([['canvas', t.autoCanvas], ['blueprint', t.autoBpView]] as const).map(([v, label]) => (
            <button
              key={v}
              type="button"
              onClick={() => setView(v)}
              aria-pressed={view === v}
              className={`inline-flex min-h-[44px] items-center rounded-full px-3.5 text-[0.82rem] font-bold transition-colors duration-[var(--dur-std)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                view === v ? 'bg-[var(--accent)] text-white' : 'st-mute hover:text-[var(--ink)]'
              }`}
            >
              {label}
            </button>
          ))}
        </div>
        {view === 'canvas' ? (
        <Section title={t.autoCanvas} hint={t.autoCanvasTouch}>
          <div
            ref={canvasRef}
            onPointerDown={canvasPointerDown}
            onPointerMove={(e) => { canvasPointerMove(e); moveDrag(e); }}
            onPointerUp={(e) => { canvasPointerUp(e); setDrag(null); }}
            onPointerCancel={(e) => { canvasPointerUp(e); setDrag(null); }}
            className="relative h-[min(58vh,520px)] w-full touch-none select-none overflow-hidden overscroll-none rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] sm:h-[520px]"
            style={{
              backgroundImage: 'radial-gradient(circle, var(--border) 1px, transparent 1px)',
              backgroundSize: '22px 22px',
              backgroundPosition: `${camera.x}px ${camera.y}px`,
            }}>
            <div className="absolute end-2 top-2 z-20 flex items-center gap-1 rounded-full border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
              <CanvasButton type="button" size="icon" variant="ghost" title={t.autoZoomOut} aria-label={t.autoZoomOut}
                onClick={() => { const el = canvasRef.current; if (el) zoomAt(0.85, el.clientWidth / 2, el.clientHeight / 2); }}>
                <Minus aria-hidden />
              </CanvasButton>
              <CanvasButton type="button" size="icon" variant="ghost" title={t.autoZoomIn} aria-label={t.autoZoomIn}
                onClick={() => { const el = canvasRef.current; if (el) zoomAt(1.18, el.clientWidth / 2, el.clientHeight / 2); }}>
                <Plus aria-hidden />
              </CanvasButton>
              <CanvasButton type="button" size="icon" variant="ghost" title={t.autoFit} aria-label={t.autoFit} onClick={fitToView}>
                <Maximize2 aria-hidden />
              </CanvasButton>
            </div>
            <svg className="pointer-events-none absolute inset-0 h-full w-full" aria-hidden>
              <defs>
                <marker id="auto-arrow-muted" viewBox="0 0 10 10" refX="9" refY="5"
                  markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                  <path d="M 0 0 L 10 5 L 0 10 z" fill="var(--border-strong)" />
                </marker>
                <marker id="auto-arrow-accent" viewBox="0 0 10 10" refX="9" refY="5"
                  markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                  <path d="M 0 0 L 10 5 L 0 10 z" fill="var(--accent)" />
                </marker>
              </defs>
              <g transform={`translate(${camera.x} ${camera.y}) scale(${camera.k})`}>
              {(graph?.edges ?? []).map((e) => {
                const a = graph!.nodes.find((n) => n.id === e.from);
                const b = graph!.nodes.find((n) => n.id === e.to);
                if (!a || !b) return null;
                const g = edgePath(a, b);
                const active = selected !== null && (e.from === selected || e.to === selected);
                return (
                  <path key={e.id} d={g.d} fill="none"
                    stroke={active ? 'var(--accent)' : 'var(--border-strong)'}
                    strokeWidth={active ? 2.4 : 1.8} strokeLinecap="round"
                    markerEnd={`url(#${active ? 'auto-arrow-accent' : 'auto-arrow-muted'})`} />
                );
              })}
              </g>
            </svg>
            <div className="absolute inset-0 origin-top-left" style={{ transform: `translate(${camera.x}px, ${camera.y}px) scale(${camera.k})` }}>
            {(graph?.edges ?? []).map((e) => {
              if (!e.label || !graph) return null;
              const a = graph.nodes.find((n) => n.id === e.from);
              const b = graph.nodes.find((n) => n.id === e.to);
              if (!a || !b) return null;
              const g = edgePath(a, b);
              return (
                <span key={`label-${e.id}`} dir="ltr"
                  className="pointer-events-none absolute -translate-x-1/2 -translate-y-1/2 rounded-full border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 font-mono text-[0.62rem] st-mute shadow-[var(--shadow-1)]"
                  style={{ left: g.mx, top: g.my }}>
                  {e.label}
                </span>
              );
            })}
            {(graph?.nodes ?? []).map((n) => {
              const meta = NODE_META[n.type] ?? NODE_META.end;
              const Icon = meta.icon;
              const isSelected = selected === n.id;
              const title = n.type === 'trigger' ? triggerLabel(t, n.config.triggerKey ?? n.key ?? '')
                : n.type === 'action' ? actionLabel(t, n.config.actionKey)
                  : n.type === 'condition' ? `${n.config.field ?? ''} ${n.config.operator ?? ''}`
                    : t.autoEndNode;
              return (
                <button key={n.id} type="button"
                  onPointerDown={(e) => startDrag(e, n)}
                  onClick={() => setSelected(n.id)}
                  aria-label={`${nodeTypeLabel(t, n.type)}: ${title}`}
                  aria-pressed={isSelected}
                  onKeyDown={(e) => {
                    if (!graph || selected !== n.id) return;
                    const step = e.shiftKey ? 24 : 8;
                    let dx = 0, dy = 0;
                    if (e.key === 'ArrowLeft') dx = -step;
                    else if (e.key === 'ArrowRight') dx = step;
                    else if (e.key === 'ArrowUp') dy = -step;
                    else if (e.key === 'ArrowDown') dy = step;
                    else if (e.key === 'Delete' || e.key === 'Backspace') {
                      e.preventDefault();
                      if (n.id !== 'trigger') deleteSelected();
                      return;
                    }
                    else return;
                    e.preventDefault();
                    mutateGraph({ ...graph, nodes: graph.nodes.map((m) => m.id === n.id
                      ? { ...m, x: Math.max(0, Math.min(600, m.x + dx)), y: Math.max(0, Math.min(440, m.y + dy)) } : m) });
                  }}
                  style={{ left: n.x, top: n.y, width: NODE_W }}
                  className={`absolute touch-none select-none rounded-[14px] border bg-[var(--surface)] p-2.5 text-start shadow-[var(--shadow-1)] transition-[box-shadow,border-color] duration-[var(--dur-std)] ease-[var(--ease-out)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                    drag?.id === n.id ? 'cursor-grabbing' : 'cursor-grab'
                  } ${meta.border} ${
                    isSelected
                      ? 'border-[var(--accent)] shadow-[var(--shadow-2)] ring-2 ring-[var(--accent-soft)]'
                      : 'border-[var(--border)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]'
                  }`}>
                  {/* Ports stay physical (left = in, right = out) because edgePath
                      draws in canvas coordinates; logical -start/-end flipped them
                      against the curve in RTL. */}
                  <span aria-hidden
                    className={`absolute -left-[5px] top-1/2 size-2.5 -translate-y-1/2 rounded-full border-2 border-[var(--surface)] ${isSelected ? 'bg-[var(--accent)]' : meta.port}`} />
                  <span aria-hidden
                    className={`absolute -right-[5px] top-1/2 size-2.5 -translate-y-1/2 rounded-full border-2 border-[var(--surface)] ${isSelected ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
                  <span className={`inline-flex items-center gap-1 rounded-full px-1.5 py-0.5 text-[0.66rem] font-bold ${meta.chip}`}>
                    <Icon className="size-3" aria-hidden />
                    {nodeTypeLabel(t, n.type)}
                  </span>
                  <span className="mt-1.5 block truncate text-[0.82rem] font-semibold leading-tight">
                    {title}
                  </span>
                  <span dir="ltr" className="mt-0.5 block truncate font-mono text-[0.62rem] st-faint">{n.id}</span>
                </button>
              );
            })}
            </div>
            <div className="pointer-events-none absolute bottom-3 left-1/2 z-20 -translate-x-1/2">
              <div role="toolbar" aria-label={t.autoNodeLibrary}
                className="pointer-events-auto flex items-center gap-0.5 rounded-full border border-[var(--border-strong)] bg-[var(--surface)] p-1 shadow-[var(--shadow-2)]">
                {([['trigger', t.autoTriggerNode], ['condition', t.autoConditionNode],
                  ['action', t.autoActionNode], ['end', t.autoEndNode]] as const).map(([type, label]) => {
                  const ItemIcon = (NODE_META[type] ?? NODE_META.end).icon;
                  const blocked = !graph || ((type === 'trigger' || type === 'end')
                    && (graph.nodes.some((x) => x.type === type)));
                  return (
                    <CanvasButton key={type} type="button" size="icon" variant="ghost"
                      title={label} aria-label={label} disabled={blocked}
                      onClick={() => addNode(type)}>
                      <ItemIcon aria-hidden />
                    </CanvasButton>
                  );
                })}
                <span aria-hidden className="mx-0.5 h-5 w-px bg-[var(--border)]" />
                <CanvasButton type="button" size="icon" variant="ghost"
                  title={t.autoDeleteNode} aria-label={t.autoDeleteNode}
                  disabled={!node || node.id === 'trigger'}
                  className="text-[var(--err)] hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
                  onClick={deleteSelected}>
                  <Trash aria-hidden />
                </CanvasButton>
              </div>
            </div>
          </div>
          <div className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
            <div className="grid gap-2 sm:grid-cols-4">
              <Field label={t.autoFrom}>
                <Select value={edgeFrom || graph?.nodes[0]?.id || ''} onChange={(e) => setEdgeFrom(e.target.value)}>{(graph?.nodes ?? []).map((n) => <option key={n.id} value={n.id}>{n.id}</option>)}</Select>
              </Field>
              <Field label={t.autoTo}>
                <Select value={edgeTo || graph?.nodes[1]?.id || graph?.nodes[0]?.id || ''} onChange={(e) => setEdgeTo(e.target.value)}>{(graph?.nodes ?? []).map((n) => <option key={n.id} value={n.id}>{n.id}</option>)}</Select>
              </Field>
              <Field label={t.autoLabel}>
                <TextInput value={edgeLabel} onChange={(e) => setEdgeLabel(e.target.value)} placeholder="true / false" />
              </Field>
              <div className="flex items-end">
                <Button type="button" disabled={(edgeFrom || graph?.nodes[0]?.id || '') === '' || (edgeTo || graph?.nodes[1]?.id || graph?.nodes[0]?.id || '') === '' || (edgeFrom || graph?.nodes[0]?.id || '') === (edgeTo || graph?.nodes[1]?.id || graph?.nodes[0]?.id || '')} onClick={() => {
                  const from = edgeFrom || graph?.nodes[0]?.id || '';
                  const to = edgeTo || graph?.nodes[1]?.id || graph?.nodes[0]?.id || '';
                  addEdge(from, to, edgeLabel);
                  setEdgeLabel('');
                }}>{t.autoAddEdge}</Button>
              </div>
            </div>
          </div>
          {graph && graph.edges.length > 0 ? (
            <ul className="mt-2 flex flex-wrap gap-1.5 text-xs">
              {graph.edges.map((e) => (
                <li key={e.id} className="flex min-h-[44px] items-center gap-1 rounded-full border border-[var(--border)] bg-[var(--surface)] ps-2.5 pe-0 shadow-[var(--shadow-1)]">
                  <span dir="ltr" className="font-mono text-[0.68rem]">{e.from} <span aria-hidden className="inline-block rtl:rotate-180">→</span> {e.to}{e.label ? ` (${e.label})` : ''}</span>
                  <button type="button" onClick={() => removeEdge(e.id)}
                    aria-label={`${t.autoDeleteEdge}: ${e.from} → ${e.to}`}
                    title={`${t.autoDeleteEdge}: ${e.from} → ${e.to}`}
                    className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-full text-sm st-faint transition-colors hover:bg-[var(--err-soft)] hover:text-[var(--err)]">
                    <span aria-hidden>×</span>
                  </button>
                </li>
              ))}
            </ul>
          ) : null}
        </Section>
        ) : (
          <BlueprintView
            graph={graph}
            selected={selected}
            onSelect={setSelected}
            onLoadGraph={loadBlueprintGraph}
            triggers={triggerDefs}
            actions={actionDefs}
            templates={catalog.data?.templates ?? []}
            engine={catalog.data?.engine ?? ''}
            generativeAi={catalog.data?.generativeAi ?? false}
            activation={detail.data?.definition.activation ?? ''}
            versionStatus={latestVersion?.status ?? null}
            usingTemplate={false}
          />
        )}
        </div>

        <Section title={t.autoConfig} hint={t.autoConfigHint}>
          {!node ? <p className="text-sm st-mute">{t.autoSelectNode}</p> : (
            <div className="flex flex-col gap-2">
              <div className="flex items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                <span className={`inline-flex size-7 shrink-0 items-center justify-center rounded-full ${(NODE_META[node.type] ?? NODE_META.end).chip}`}>
                  {(() => { const ItemIcon = (NODE_META[node.type] ?? NODE_META.end).icon; return <ItemIcon className="size-3.5" aria-hidden />; })()}
                </span>
                <div className="min-w-0">
                  <p className="text-[0.66rem] font-bold st-faint">{nodeTypeLabel(t, node.type)}</p>
                  <p className="truncate font-mono text-[0.68rem]" dir="ltr">{node.id}</p>
                </div>
              </div>
              {node.type === 'trigger' ? (
                <>
                  <Field label={t.autoTrigger}>
                    <Select value={node.config.triggerKey ?? node.key ?? ''} disabled>
                      {triggerDefs.map((x) => <option key={x.key} value={x.key}>{triggerLabel(t, x.key)}</option>)}
                    </Select>
                  </Field>
                  {(node.config.triggerKey ?? node.key ?? '').startsWith('schedule') ? (
                    <>
                      <Field label={t.autoTime}>
                        <TextInput type="time" dir="ltr" value={node.config.time ?? ''} onChange={(e) => updateConfig(node.id, 'time', e.target.value)} />
                      </Field>
                      <Field label={t.autoTimezone}>
                        <TextInput dir="ltr" value={node.config.timezone ?? ''} onChange={(e) => updateConfig(node.id, 'timezone', e.target.value)} placeholder="UTC" list="auto-tz-list" />
                        <datalist id="auto-tz-list">
                          {['UTC', 'Europe/Berlin', 'Asia/Dubai', 'Asia/Tehran', 'Asia/Baghdad'].map((z) => <option key={z} value={z} />)}
                        </datalist>
                      </Field>
                      {(node.config.triggerKey ?? node.key ?? '') === 'schedule.weekly' ? (
                        <Field label={t.autoWeekday}>
                          <Select value={node.config.weekday ?? '1'} onChange={(e) => updateConfig(node.id, 'weekday', e.target.value)}>
                            {[0, 1, 2, 3, 4, 5, 6].map((d) => {
                              const base = new Date(Date.UTC(2026, 10, 15 + d));
                              const label = new Intl.DateTimeFormat(lang, { weekday: 'long' }).format(base);
                              return <option key={d} value={String(d)}>{label}</option>;
                            })}
                          </Select>
                        </Field>
                      ) : null}
                    </>
                  ) : null}
                </>
              ) : null}
              {node.type === 'condition' ? <>
                <Field label={t.autoField}>
                  <Select value={node.config.field ?? ''} onChange={(e) => updateConfig(node.id, 'field', e.target.value)}>
                    {['event.action', 'event.resourceId', 'event.detail'].map((f) => <option key={f} value={f}>{f}</option>)}
                  </Select>
                </Field>
                <Field label={t.autoOperator}>
                  <Select value={node.config.operator ?? ''} onChange={(e) => updateConfig(node.id, 'operator', e.target.value)}>
                    {['equals', 'notEquals', 'contains', 'isEmpty', 'isNotEmpty'].map((x) => <option key={x} value={x}>{x}</option>)}
                  </Select>
                </Field>
                <Field label={t.autoValue}><TextInput value={node.config.value ?? ''} onChange={(e) => updateConfig(node.id, 'value', e.target.value)} /></Field>
              </> : null}
              {node.type === 'action' ? <>
                <Field label={t.autoAction}>
                  <Select value={node.config.actionKey ?? ''} onChange={(e) => updateConfig(node.id, 'actionKey', e.target.value)}>
                    {actionDefs.map((a) => <option key={a.key} value={a.key}>{actionLabel(t, a.key)}</option>)}
                  </Select>
                </Field>
                {node.config.actionKey === 'notification.send' ? <>
                  <Field label={t.autoRecipient}>
                    <Select value={node.config.recipientMembershipId ?? ''} onChange={(e) => updateConfig(node.id, 'recipientMembershipId', e.target.value)}>
                      <option value="">—</option>
                      {memberList.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName} · {m.email}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.autoEventType}>
                    <Select value={node.config.eventType ?? ''} onChange={(e) => updateConfig(node.id, 'eventType', e.target.value)}>
                      {['review-requested', 'task-assigned', 'qc-failed', 'rework-created', 'case-assigned'].map((x) => <option key={x} value={x}>{eventCopy(x, t).title}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.autoNotifCategory}>
                    <Select value={node.config.category ?? ''} onChange={(e) => updateConfig(node.id, 'category', e.target.value)}>
                      {['case', 'production', 'quality', 'design', 'support'].map((x) => <option key={x} value={x}>{categoryLabel(x, t)}</option>)}
                    </Select>
                  </Field>
                </> : null}
                {node.config.actionKey === 'task.create' ? <>
                  <Field label={t.autoCaseId}><TextInput value={node.config.caseId ?? ''} onChange={(e) => updateConfig(node.id, 'caseId', e.target.value)} placeholder="{{event.resourceId}}" /></Field>
                  <Field label={t.autoTaskTitle}><TextInput value={node.config.title ?? ''} onChange={(e) => updateConfig(node.id, 'title', e.target.value)} /></Field>
                  <Field label={t.autoNotes}><TextArea value={node.config.notes ?? ''} onChange={(e) => updateConfig(node.id, 'notes', e.target.value)} /></Field>
                  <Field label={t.autoPriority}>
                    <Select value={node.config.priority ?? 'Normal'} onChange={(e) => updateConfig(node.id, 'priority', e.target.value)}>
                      {['Low', 'Normal', 'High', 'Urgent'].map((x) => <option key={x} value={x}>{(t as unknown as Record<string, string>)[`prio${x}`] ?? x}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.autoAssignee}>
                    <Select value={node.config.assigneeMembershipId ?? ''} onChange={(e) => updateConfig(node.id, 'assigneeMembershipId', e.target.value)}>
                      <option value="">—</option>
                      {memberList.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                    </Select>
                  </Field>
                </> : null}
              </> : null}
            </div>
          )}
          <div className="mt-2 flex flex-col gap-2">
            <Field label={t.autoChangeNote}><TextInput value={changeNote} maxLength={200} onChange={(e) => setChangeNote(e.target.value)} /></Field>
          </div>
          <div className="mt-3 grid grid-cols-2 gap-2 border-t border-[var(--border)] pt-3 text-xs">
            <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5">
              <p className="st-faint">{t.autoRisk}</p>
              <p className="tnum text-base font-semibold leading-tight">{current.riskLevel}</p>
            </div>
            <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5">
              <p className="st-faint">{t.autoVersion}</p>
              <p className="tnum text-base font-semibold leading-tight">v{latestVersion?.versionNumber ?? 0}</p>
            </div>
            <div className="col-span-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5">
              <p className="st-faint">{t.autoPermissions}</p>
              <p className="truncate font-mono text-[0.68rem]" dir="ltr">{current.permissions.join(', ') || '—'}</p>
            </div>
          </div>
        </Section>
      </div>

      <div className="mt-4 grid gap-4 lg:grid-cols-2">
        <Section title={t.autoDiagnostics} hint={t.autoDiagnosticsHint}>
          <div className="flex flex-col gap-2">
            <div className="grid gap-2 sm:grid-cols-2">
              <Field label={t.autoEventAction}><TextInput value={eventAction} onChange={(e) => setEventAction(e.target.value)} /></Field>
              <Field label={t.autoResourceId}><TextInput value={resourceId} onChange={(e) => setResourceId(e.target.value)} /></Field>
            </div>
            {validation ? (
              <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                <p className="flex items-center gap-1.5 text-sm font-semibold">
                  <span aria-hidden className={`size-2 rounded-full ${validation.valid ? 'bg-[var(--ok)]' : 'bg-[var(--err)]'}`} />
                  {validation.valid ? t.autoValid : t.autoInvalid}
                </p>
                <ul className="mt-1.5 flex flex-col gap-1 text-xs">
                  {validation.issues.map((i, ix) => {
                    const node = i.nodeId ? validationNodeLabel(t, i.nodeId) : null;
                    return (
                      <li key={ix} className={i.severity === 'error' ? 'st-err' : 'st-mute'}>
                        {node ? <span className="me-1 rounded bg-[var(--surface-2)] px-1 text-[0.65rem] font-semibold">{node}</span> : null}
                        {validationIssueText(t, i)}
                      </li>
                    );
                  })}
                </ul>
                <p className="mt-1.5 text-xs st-faint">{t.autoRisk}: {validation.riskLevel} · {validation.approvalRequired ? t.autoApprovalRequired : t.autoApprovalNotRequired}</p>
              </div>
            ) : null}
            {simulation ? (
              <div role="status" className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)]">
                <p className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs font-semibold">
                  {t.autoSimulation} · {simulation.sideEffects ? t.autoSideEffects : t.autoNoSideEffects}
                </p>
                <p className="border-b border-[var(--border)] px-2.5 py-1 font-mono text-[0.65rem] st-faint" dir="ltr">
                  {simulation.triggerEvent} · {simulation.method}
                </p>
                <ol className="flex flex-col divide-y divide-[var(--border)] text-xs">
                  {simulation.steps.map((s, i) => (
                    <li key={i} className="flex flex-wrap items-center gap-1.5 px-2.5 py-1.5">
                      <span className="inline-flex size-5 shrink-0 items-center justify-center rounded-full bg-[var(--surface-2)] text-[0.62rem] font-bold">{i + 1}</span>
                      <span className="font-mono text-[0.68rem]" dir="ltr">{s.nodeId}</span>
                      <Pill tone={statusTone(s.status)}><StatusText code={s.status} /></Pill>
                      {s.summary ? <span className="min-w-0 break-words st-mute">{s.summary}</span> : null}
                    </li>
                  ))}
                </ol>
                {simulation.warnings.map((w) => <p key={w} className="border-t border-[var(--border)] px-2.5 py-1 text-xs st-mute">{w}</p>)}
              </div>
            ) : null}
          </div>
        </Section>

        <Section title={t.autoExecutions} hint={t.autoExecutionHint}>
          {executions.loading && !executions.data ? <Skeleton lines={3} /> : executions.error && !executions.data ? (
            <ErrorBox error={executions.error} onRetry={executions.refresh} />
          ) : !executions.data || executions.data.length === 0 ? <Empty>{t.autoNoExecutions}</Empty> : (
            <ul className="flex max-h-[420px] flex-col gap-1.5 overflow-y-auto">
              {executions.data.map((e) => (
                <li key={e.executionId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
                  <button type="button" className="w-full text-start" onClick={() => void openRun(e.executionId)}>
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="flex min-w-0 items-center gap-2">
                        <span aria-hidden className={`size-2 shrink-0 rounded-full ${
                          e.status === 'Succeeded' ? 'bg-[var(--ok)]'
                            : e.status === 'Failed' ? 'bg-[var(--err)]'
                              : e.status === 'Running' ? 'bg-[var(--info)]' : 'bg-[var(--border-strong)]'
                        }`} />
                        <span className="truncate text-sm font-semibold">{triggerLabel(t, e.triggerKey)} · {e.triggerKind === 'manual' ? t.autoExecute : e.triggerKind === 'event' ? t.autoTrigger : e.triggerKind}</span>
                      </span>
                      <Pill tone={statusTone(e.status)}><StatusText code={e.status} /></Pill>
                    </div>
                    <p className="mt-0.5 text-[0.68rem] st-faint">{e.executionId.slice(0, 8)} · {formatDateTime(e.startedAtUtc, lang)}</p>
                    {e.errorMessage ? <p className="mt-1 text-xs text-[var(--err)]">{e.errorMessage}</p> : null}
                  </button>
                  {e.status === 'Running' || e.status === 'Pending' ? (
                    <button type="button" disabled={busy !== null}
                      onClick={() => void cancelRun(e.executionId)}
                      className="mt-1 inline-flex min-h-[44px] items-center px-1 text-xs underline disabled:opacity-50">
                      {busy === `cancel:${e.executionId}` ? t.autoCancelling : t.autoCancelRun}
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
          {runDetail ? (
            <div className="mt-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)]">
              <p className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs font-semibold">{t.autoExecutionDetail}</p>
              <ul className="flex flex-col divide-y divide-[var(--border)] text-xs">
                {runDetail.nodes.map((n) => (
                  <li key={n.nodeExecutionId} className="flex flex-wrap items-center justify-between gap-2 px-2.5 py-1.5">
                    <span className="min-w-0 truncate font-mono text-[0.68rem]" dir="ltr">
                      {n.nodeId} · {n.nodeType}
                    </span>
                    <Pill tone={statusTone(n.status)}><StatusText code={n.status} /></Pill>
                    {n.errorMessage ? <span className="w-full break-words text-[var(--err)]">{n.errorMessage}</span> : null}
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
        </Section>
      </div>

      <div className="mt-4">
        <Section title={t.autoVersions} hint={t.autoVersionsHint}>
          <div className="flex flex-col gap-2">
            <ul className="flex flex-col gap-1.5 text-sm">
              {current.versions.map((v) => (
                <li key={v.versionId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5">
                  <span className="flex min-w-0 items-center gap-2">
                    <span className="inline-flex shrink-0 items-center rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono text-[0.68rem] font-semibold">v{v.versionNumber}</span>
                    <span className="min-w-0 truncate text-xs"><span className="font-mono text-[0.68rem] st-mute" dir="ltr">{triggerLabel(t, v.triggerKey)}</span> · {v.changeSummary ?? '—'}</span>
                  </span>
                  <Pill tone={statusTone(v.status)}>{v.status}</Pill>
                </li>
              ))}
            </ul>
            <Field label={t.autoReviewNote}>
              <TextInput value={reviewNote} maxLength={1000} onChange={(e) => setReviewNote(e.target.value)} />
            </Field>
            <p className="text-xs st-mute">{t.autoPublishedPinned}</p>
          </div>
        </Section>
      </div>
    </Page>
  );
}
