// Automation blueprint: a read-oriented rendering of the live automation
// graph in a blueprint visual idiom. It shows exactly what the builder holds —
// the same nodes, edges, catalog labels and engine record — with no invented
// integrations, no external imagery and no second editor. Editing stays in the
// canvas; the blueprint visualizes, and the gallery loads real templates.
import { useMemo } from 'react';
import { Pill, Section, StatusText } from '../ui';
import { useLang } from '../../i18n/lang';
import type { Dict } from '../../i18n/strings';
import {
  NODE_META,
  NODE_W,
  actionLabel,
  edgePath,
  nodeTypeLabel,
  templateDescription,
  templateLabel,
  templateSafetyNote,
  triggerLabel,
  type ActionDef,
  type Graph,
  type TemplateDef,
  type TriggerDef,
} from '../../pages/AutomationBuilder';

export interface BlueprintViewProps {  graph: Graph | null;
  selected: string | null;
  onSelect: (id: string) => void;
  onLoadGraph: (graph: Graph) => void;
  triggers: TriggerDef[];
  actions: ActionDef[];
  templates: TemplateDef[];
  engine: string;
  generativeAi: boolean;
  activation: string;
  versionStatus: string | null;
  usingTemplate: boolean;
}

function triggerPermission(triggers: TriggerDef[], triggerKey: string): string | null {
  return triggers.find((x) => x.key === triggerKey)?.requiredPermission ?? null;
}

function actionDef(actions: ActionDef[], actionKey?: string | null): ActionDef | null {
  if (!actionKey) return null;
  return actions.find((x) => x.key === actionKey) ?? null;
}

function nodeTitle(
  t: Dict,
  n: Graph['nodes'][number],
): string {
  if (n.type === 'trigger') return triggerLabel(t, n.config.triggerKey ?? n.key ?? '');
  if (n.type === 'action') return actionLabel(t, n.config.actionKey);
  if (n.type === 'condition') return `${n.config.field ?? ''} ${n.config.operator ?? ''} ${n.config.value ?? ''}`.trim();
  return t.autoEndNode;
}

function NodeCard({
  node, selected, onSelect, triggers, actions,
}: {
  node: Graph['nodes'][number];
  selected: boolean;
  onSelect: (id: string) => void;
  triggers: TriggerDef[];
  actions: ActionDef[];
}) {
  const { t } = useLang();
  const dict = t as unknown as Dict;
  const meta = NODE_META[node.type] ?? NODE_META.end;
  const Icon = meta.icon;
  const act = node.type === 'action' ? actionDef(actions, node.config.actionKey) : null;
  const specs: Array<[string, string]> = [];
  if (node.type === 'trigger') {
    specs.push([t.autoBpKind, triggerLabel(dict, node.config.triggerKey ?? node.key ?? '')]);
    const perm = triggerPermission(triggers, node.config.triggerKey ?? node.key ?? '');
    if (perm) specs.push([t.autoPermissions, perm]);
  } else if (node.type === 'action' && act) {
    specs.push([t.autoAction, actionLabel(dict, act.key)]);
    specs.push([t.autoPermissions, act.requiredPermission]);
  } else if (node.type === 'condition') {
    Object.entries(node.config).slice(0, 3).forEach(([k, v]) => specs.push([k, v]));
  }
  return (
    <button
      type="button"
      data-testid="blueprint-node"
      onClick={() => onSelect(node.id)}
      aria-pressed={selected}
      aria-label={`${nodeTypeLabel(dict, node.type)}: ${nodeTitle(dict, node)}`}
      style={{ left: node.x, top: node.y, width: NODE_W, height: CARD_H }}
      className={`absolute flex flex-col gap-1.5 rounded-[var(--r-md)] border bg-[var(--surface)] p-2.5 text-start shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] ease-[var(--ease-out)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${meta.border} ${
        selected
          ? 'border-[var(--accent)] shadow-[var(--shadow-2)] ring-2 ring-[var(--accent-soft)]'
          : 'border-[var(--border)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]'
      }`}
    >
      <span aria-hidden className={`absolute -left-[5px] top-1/2 size-2.5 -translate-y-1/2 rounded-full border-2 border-[var(--surface)] ${selected ? 'bg-[var(--accent)]' : meta.port}`} />
      <span aria-hidden className={`absolute -right-[5px] top-1/2 size-2.5 -translate-y-1/2 rounded-full border-2 border-[var(--surface)] ${selected ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
      <span className={`inline-flex w-fit items-center gap-1 rounded-full px-1.5 py-0.5 text-[0.66rem] font-bold ${meta.chip}`}>
        <Icon className="size-3" aria-hidden />
        {nodeTypeLabel(dict, node.type)}
      </span>
      <span className="block truncate text-[0.82rem] font-semibold leading-tight">{nodeTitle(dict, node)}</span>
      {act?.requiresApproval ? (
        <span className="w-fit rounded-full bg-[var(--warn-soft)] px-1.5 py-0.5 text-[0.62rem] font-bold text-[var(--warn)]">{t.autoApprovalRequired}</span>
      ) : null}
      {specs.length > 0 ? (
        <dl className="mt-0.5 flex min-w-0 flex-col gap-0.5 border-t border-[var(--border)] pt-1.5 text-[0.66rem] leading-snug">
          {specs.slice(0, 3).map(([k, v]) => (
            <div key={k} className="flex min-w-0 items-baseline justify-between gap-2">
              <dt className="shrink-0 st-faint">{k}</dt>
              <dd dir="ltr" className="min-w-0 flex-1 truncate text-end font-mono st-mute">{v}</dd>
            </div>
          ))}
        </dl>
      ) : null}
      <span dir="ltr" className="block truncate font-mono text-[0.6rem] st-faint">{node.id}</span>
    </button>
  );
}

/** Real rendered card height: chip + title + up to three spec rows + id. The
 *  connector geometry uses NODE_H, but the frame must reserve the taller card. */
const CARD_H = 132;

export function BlueprintView(props: BlueprintViewProps) {
  const { t } = useLang();
  const {
    graph, selected, onSelect, onLoadGraph, triggers, actions, templates,
    engine, generativeAi, activation, versionStatus, usingTemplate,
  } = props;
  const bounds = useMemo(() => {
    if (!graph || graph.nodes.length === 0) return { minX: 0, minY: 0, w: 640, h: 320 };
    const xs = graph.nodes.map((n) => n.x);
    const ys = graph.nodes.map((n) => n.y);
    const minX = Math.max(0, Math.min(...xs) - 24);
    const minY = Math.max(0, Math.min(...ys) - 24);
    const w = Math.max(...xs) + NODE_W + 48 - minX;
    // Cards render taller than NODE_H (chip + title + spec rows + id), so the
    // frame must reserve the real card height or the last row is clipped.
    const h = Math.max(...ys) + CARD_H + 32 - minY;
    return { minX, minY, w, h };
  }, [graph]);
  // Offset every node into the frame. The previous version computed minX/minY
  // but never applied them, so a graph starting at y=120 rendered inside a
  // 148px strip and most of each card was hidden.
  const laidOut = useMemo(() => {
    if (!graph) return null;
    return graph.nodes.map((n) => ({ ...n, x: n.x - bounds.minX, y: n.y - bounds.minY }));
  }, [graph, bounds]);
  const edges = useMemo(() => {
    if (!graph || !laidOut) return [];
    const byId = new Map(laidOut.map((n) => [n.id, n]));
    return graph.edges.flatMap((e) => {
      const a = byId.get(e.from);
      const b = byId.get(e.to);
      if (!a || !b) return [];
      return [{ ...edgePath(a, b), id: e.id, label: e.label ?? null, active: selected !== null && (e.from === selected || e.to === selected) }];
    });
  }, [graph, laidOut, selected]);
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <div data-testid="blueprint-engine" className="flex flex-wrap items-center gap-x-3 gap-y-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs">
        <span className="inline-flex items-center gap-1.5 rounded-full bg-[var(--info-soft)] px-2 py-0.5 font-bold text-[var(--info)]">
          <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
          {t.autoBpEngine}
        </span>
        <span dir="ltr" className="font-mono st-mute">{engine}</span>
        <span className="st-faint">{generativeAi ? t.autoBpGenerative : t.autoBpRuleBased}</span>
        <span className="ms-auto inline-flex items-center gap-1.5">
          <span className="st-faint">{t.autoBpStatus}</span>
          <Pill tone="info"><StatusText code={versionStatus ?? activation} /></Pill>
        </span>
      </div>

      {graph && graph.nodes.length > 0 ? (
        <>
          <div data-testid="blueprint-canvas" className="relative hidden w-full overflow-x-auto rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] lg:block" role="group" aria-label={t.autoBpCanvasLabel}>
            <div className="relative" style={{ width: bounds.w, height: bounds.h }}>
              <svg className="pointer-events-none absolute inset-0" width={bounds.w} height={bounds.h} aria-hidden>
                <defs>
                  <marker id="bp-arrow-muted" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                    <path d="M 0 0 L 10 5 L 0 10 z" fill="var(--border-strong)" />
                  </marker>
                  <marker id="bp-arrow-accent" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                    <path d="M 0 0 L 10 5 L 0 10 z" fill="var(--accent)" />
                  </marker>
                </defs>
                {edges.map((g) => (
                  <g key={g.id}>
                    <path d={g.d} fill="none" stroke={g.active ? 'var(--accent)' : 'var(--border-strong)'} strokeWidth={g.active ? 2.4 : 1.8} strokeLinecap="round" markerEnd={`url(#${g.active ? 'bp-arrow-accent' : 'bp-arrow-muted'})`} />
                    {g.label ? (
                      <text x={(g as { mx: number }).mx} y={(g as { my: number }).my} textAnchor="middle" className="fill-[var(--ink-3)]" fontSize="10" fontFamily="var(--font-mono)">{g.label}</text>
                    ) : null}
                  </g>
                ))}
              </svg>
              {(laidOut ?? graph.nodes).map((n) => (
                <NodeCard key={n.id} node={n} selected={selected === n.id} onSelect={onSelect} triggers={triggers} actions={actions} />
              ))}
            </div>
          </div>

          <ol className="flex min-w-0 flex-col gap-0 lg:hidden" aria-label={t.autoBpStepsLabel}>
            {graph.nodes.map((n, i) => (
              <li key={n.id} className="relative min-w-0 pb-3 ps-7 last:pb-0">
                {i < graph.nodes.length - 1 ? (
                  <span aria-hidden className="absolute bottom-0 start-[13px] top-8 w-px bg-[var(--border-strong)]" />
                ) : null}
                <span aria-hidden className="tnum absolute start-0 top-0 flex size-7 items-center justify-center rounded-full border border-[var(--border-strong)] bg-[var(--surface)] text-[0.7rem] font-extrabold st-mute">
                  {i + 1}
                </span>
                <button
                  type="button"
                  data-testid="blueprint-node"
                  onClick={() => onSelect(n.id)}
                  aria-pressed={selected === n.id}
                  aria-label={`${nodeTypeLabel(t as unknown as Dict, n.type)}: ${nodeTitle(t as unknown as Dict, n)}`}
                  className={`flex min-h-[44px] w-full flex-col gap-0.5 rounded-[var(--r-md)] border bg-[var(--surface)] px-3 py-2 text-start shadow-[var(--shadow-1)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${selected === n.id ? 'border-[var(--accent)]' : 'border-[var(--border)]'}`}
                >
                  <span className="truncate text-[0.85rem] font-semibold">{nodeTitle(t as unknown as Dict, n)}</span>
                  <span className="font-mono text-[0.64rem] st-faint" dir="ltr">{nodeTypeLabel(t as unknown as Dict, n.type)} · {n.id}</span>
                </button>
              </li>
            ))}
          </ol>
        </>
      ) : (
        <div className="rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] p-6 text-center">
          <p className="text-sm font-semibold">{t.autoBpEmpty}</p>
          <p className="mx-auto mt-1 max-w-[46ch] text-sm st-mute">{t.autoBpEmptyHint}</p>
        </div>
      )}

      <Section title={t.autoBpTemplates} hint={t.autoBpTemplatesHint}>
        <ul className="grid min-w-0 grid-cols-1 gap-2.5 sm:grid-cols-2">
          {templates.map((tpl) => (
            <li key={tpl.key} data-testid="blueprint-template" className="flex min-w-0 flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <p className="truncate text-[0.9rem] font-bold">{templateLabel(t as unknown as Dict, tpl)}</p>
              <p className="min-h-10 text-[0.8rem] leading-relaxed st-mute">{templateDescription(t as unknown as Dict, tpl)}</p>
              <p className="flex flex-wrap items-center gap-1.5 text-[0.72rem] st-faint">
                <span>{triggerLabel(t as unknown as Dict, tpl.triggerKey)}</span>
                {tpl.approvalRequired ? <Pill tone="warn">{t.autoApprovalRequired}</Pill> : null}
              </p>
              <p className="text-[0.72rem] st-faint">{templateSafetyNote(t as unknown as Dict, tpl)}</p>
              <div className="mt-auto pt-1">
                <button
                  type="button"
                  disabled={usingTemplate || !graph}
                  onClick={() => onLoadGraph(tpl.graph)}
                  className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--accent)] px-3 text-[0.82rem] font-bold text-[var(--accent-ink)] transition-colors duration-[var(--dur-std)] hover:bg-[var(--accent-soft)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:cursor-not-allowed disabled:opacity-50 dark:text-[var(--accent)]"
                >
                  {usingTemplate ? t.autoCreating : t.autoUseTemplate}
                </button>
              </div>
            </li>
          ))}
        </ul>
        {templates.length === 0 ? <p className="text-sm st-mute" role="status">{t.autoNoTemplates}</p> : null}
      </Section>
    </div>
  );
}
