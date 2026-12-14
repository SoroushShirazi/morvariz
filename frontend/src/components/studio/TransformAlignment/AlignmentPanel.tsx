// ITEM 09 — manual alignment workflow panel (presentational + validation).
//
// Flow: select source + reference (explicit refs, reference never moves) →
// pick landmark pairs (guided: source point, then reference point; ≥3) →
// validate+solve (rigid least-squares ONLY, never silent scale) → preview
// with per-pair residuals → apply / cancel / reset.
//
// Guards: duplicate/collinear/poor-distribution pairs rejected with the
// invalid message; failed runs never overwrite an existing valid solution
// (the host keeps the previous record; SOLVE_FAIL path). Cancel restores
// the exact pre-align transform. Reference selection excludes the source.

import { SecondaryButton } from '../../ui';
import type { TransformAlignmentCopy } from './copy';
import type { TA_LandmarkPair } from './types';

export interface TA_ModelOption {
  id: string;
  name: string;
  locked?: boolean;
}

export type TA_AlignStatus = 'idle' | 'picking' | 'ready' | 'preview' | 'applied' | 'error' | 'loading' | 'denied';

export interface TA_SolutionView {
  rms: number;
  residuals: number[];
}

export interface AlignmentPanelProps {
  copy: TransformAlignmentCopy;
  status: TA_AlignStatus;
  models: TA_ModelOption[];
  sourceId: string | null;
  refId: string | null;
  picking: boolean;
  stagedSource: boolean;
  pairs: TA_LandmarkPair[];
  solution: TA_SolutionView | null;
  solutionError: string | null;
  appliedSourceId: string | null;
  onSelectSource: (id: string | null) => void;
  onSelectRef: (id: string | null) => void;
  onTogglePicking: () => void;
  onRemovePair: (id: string) => void;
  onClear: () => void;
  onSolve: () => void;
  onApply: () => void;
  onCancelPreview: () => void;
  onReset: () => void;
  onRetry?: () => void;
}

export function AlignmentPanel(props: AlignmentPanelProps) {
  const { copy, status } = props;
  if (status === 'loading') {
    return (
      <div role="status" aria-live="polite" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
        <p className="text-sm st-mute">{copy.loading}</p>
      </div>
    );
  }
  if (status === 'denied') {
    return (
      <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
        <h3 className="mb-1 text-sm font-semibold">{copy.manualTitle}</h3>
        <p className="text-sm st-mute">{copy.lockNote}</p>
      </div>
    );
  }
  if (status === 'error') {
    return (
      <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3">
        <h3 className="mb-1 text-sm font-semibold">{copy.manualTitle}</h3>
        <p className="text-sm st-err">{props.solutionError ?? copy.invalid}</p>
        {props.onRetry ? (
          <button type="button" onClick={props.onRetry} className="mt-1 min-h-[44px] underline">
            {copy.retry}
          </button>
        ) : null}
      </div>
    );
  }
  const refOptions = props.models.filter((m) => m.id !== props.sourceId);
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <h3 className="mb-2 text-sm font-semibold">{copy.manualTitle}</h3>
      {props.models.length < 2 ? (
        <p className="text-xs st-mute">{copy.needTwo}</p>
      ) : (
        <>
          <div className="flex flex-col gap-1.5">
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{copy.source}</span>
              <select
                value={props.sourceId ?? ''}
                onChange={(e) => props.onSelectSource(e.target.value || null)}
                aria-label={copy.source}
                className="min-h-[44px] flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              >
                <option value="">—</option>
                {props.models.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.name}{m.locked ? ' · locked' : ''}
                  </option>
                ))}
              </select>
            </label>
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{copy.reference}</span>
              <select
                value={props.refId ?? ''}
                onChange={(e) => props.onSelectRef(e.target.value || null)}
                aria-label={copy.reference}
                className="min-h-[44px] flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              >
                <option value="">—</option>
                {refOptions.map((m) => (
                  <option key={m.id} value={m.id}>{m.name}</option>
                ))}
              </select>
            </label>
          </div>
          <p className="mt-1 text-xs st-faint">{copy.lockNote}</p>
          {props.sourceId && props.refId ? (
            <>
              <div className="mt-2 flex flex-wrap gap-1.5">
                <SecondaryButton
                  type="button"
                  aria-pressed={props.picking}
                  title={props.picking ? 'Stop guided pair picking (Esc)' : 'Pick landmark pairs: click a source point, then the matching reference point'}
                  onClick={props.onTogglePicking}
                >
                  {props.picking ? copy.stopPicking : copy.pick}
                </SecondaryButton>
                <SecondaryButton
                  type="button"
                  disabled={props.pairs.length === 0}
                  title="Remove all landmark pairs (solution invalidated)"
                  onClick={props.onClear}
                >
                  {copy.alignClear}
                </SecondaryButton>
              </div>
              {props.picking ? (
                <p role="status" className="mt-1 text-xs st-mute">
                  {props.stagedSource
                    ? 'Source point staged — now click the matching reference point.'
                    : 'Click a source point, then the matching reference point.'}
                </p>
              ) : null}
              {props.pairs.length > 0 ? (
                <div className="mt-2">
                  <p className="tnum mb-1 text-xs st-mute" dir="ltr">
                    {copy.pairs}: {props.pairs.length}
                  </p>
                  <ul className="flex max-h-40 flex-col gap-1 overflow-auto">
                    {props.pairs.map((p, i) => (
                      <li
                        key={p.id}
                        className="tnum flex items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5 text-xs"
                        dir="ltr"
                      >
                        <span className="min-w-0 truncate">
                          #{i + 1} S({p.source.x.toFixed(2)}, {p.source.y.toFixed(2)}, {p.source.z.toFixed(2)})
                          {' → '}
                          R({p.reference.x.toFixed(2)}, {p.reference.y.toFixed(2)}, {p.reference.z.toFixed(2)})
                        </span>
                        <button
                          type="button"
                          onClick={() => props.onRemovePair(p.id)}
                          aria-label={`Remove pair ${i + 1}`}
                          className="min-h-[44px] min-w-[44px] shrink-0 text-xs text-[var(--err)]"
                        >
                          ×
                        </button>
                      </li>
                    ))}
                  </ul>
                  {props.solution ? (
                    <div className="mt-1.5 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <p className="tnum text-xs st-mute" dir="ltr">
                        {copy.rms}: {props.solution.rms.toFixed(4)}
                      </p>
                      <ul className="tnum mt-1 text-[0.7rem] st-faint" dir="ltr">
                        {props.solution.residuals.map((r, i) => (
                          <li key={i}>pair #{i + 1}: residual {r.toFixed(4)}</li>
                        ))}
                      </ul>
                    </div>
                  ) : null}
                  {props.solutionError ? (
                    <p role="alert" className="mt-1 text-xs st-err">{props.solutionError}</p>
                  ) : null}
                  <div className="mt-2 flex flex-wrap gap-1.5">
                    <SecondaryButton
                      type="button"
                      disabled={props.pairs.length < 3}
                      title="Validate pairs and solve the rigid transform (rotation + translation only, never scale)"
                      onClick={props.onSolve}
                    >
                      {copy.validateSolve}
                    </SecondaryButton>
                    {props.solution ? (
                      <>
                        <button
                          type="button"
                          title="Apply the previewed transform to the source (commits one history entry; reference never moves)"
                          onClick={props.onApply}
                          className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)]"
                        >
                          {copy.alignApply}
                        </button>
                        <SecondaryButton
                          type="button"
                          title="Discard the preview; keep the pairs (Esc)"
                          onClick={props.onCancelPreview}
                        >
                          {copy.cancel}
                        </SecondaryButton>
                      </>
                    ) : null}
                    <SecondaryButton
                      type="button"
                      disabled={props.pairs.length === 0 && !props.appliedSourceId}
                      title="Clear pairs and solution; restore the pre-align transform"
                      onClick={props.onReset}
                    >
                      {copy.alignReset}
                    </SecondaryButton>
                  </div>
                </div>
              ) : (
                <p className="mt-1 text-xs st-faint">{copy.invalid}</p>
              )}
            </>
          ) : null}
        </>
      )}
    </div>
  );
}
