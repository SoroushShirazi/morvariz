// ITEM 09 — compact transform toolbar (presentational, no store import).
//
// Contract: mode + space + reset-part + apply/cancel. Tooltips name the
// effect (title attr). Coords are never mirrored: numeric readout stays
// dir="ltr". Keyboard: buttons are native (Enter/Space activate); Escape
// cancels the preview (handled by the host on the wrapping panel — see
// onCancel + CANCEL_EXPLAIN). 44px targets. No motion beyond inherited
// button transitions (transform/opacity only, reduced-motion safe).

import { SecondaryButton } from '../../ui';
import type { TransformAlignmentCopy } from './copy';
import type { TA_GizmoMode, TA_Space } from './types';

export type TA_ToolbarStatus = 'ready' | 'empty' | 'loading' | 'error' | 'denied';

export interface TransformToolbarProps {
  copy: TransformAlignmentCopy;
  status: TA_ToolbarStatus;
  gizmo: TA_GizmoMode;
  space: TA_Space;
  locked: boolean;
  /** False for points clouds (no draggable surface) — scale stays numeric. */
  gizmoAvailable: boolean;
  dirty: boolean;
  previewing: boolean;
  error?: unknown;
  onRetry?: () => void;
  onGizmoChange: (mode: TA_GizmoMode) => void;
  onSpaceChange: (space: TA_Space) => void;
  onResetPart: (part: 'position' | 'rotation' | 'scale' | 'all') => void;
  onApply: () => void;
  onCancel: () => void;
}

const MIN_H = 'min-h-[44px]';

export function TransformToolbar(props: TransformToolbarProps) {
  const { copy, status } = props;
  if (status === 'loading') {
    return (
      <div role="status" aria-live="polite" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
        <p className="text-sm st-mute">{copy.loading}</p>
      </div>
    );
  }
  if (status === 'error') {
    return (
      <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3">
        <p className="text-sm st-err">{copy.retry}</p>
        {props.onRetry ? (
          <button type="button" onClick={props.onRetry} className={`${MIN_H} mt-1 underline`}>
            {copy.retry}
          </button>
        ) : null}
      </div>
    );
  }
  if (status === 'denied') {
    return (
      <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
        <p className="text-sm st-mute">{copy.lockNote}</p>
      </div>
    );
  }
  if (status === 'empty') {
    return (
      <div className="rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-6 text-center">
        <p className="text-sm st-mute">{copy.empty}</p>
      </div>
    );
  }
  const modeDisabled = props.locked || !props.gizmoAvailable;
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="mb-1 flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-sm font-semibold">{copy.title}</h3>
        {props.previewing ? (
          <span role="status" className="tnum rounded-[var(--r-pill)] bg-[var(--warn-soft)] px-2 py-0.5 text-xs font-semibold text-[var(--warn)]" dir="ltr">
            {copy.preview}
          </span>
        ) : null}
      </div>
      <p className="mb-2 text-xs st-faint">{copy.hint}</p>
      {/* Gizmo mode: scale has no viewport handle (numeric-only, guarded). */}
      <div role="group" aria-label={copy.title} className="mb-2 flex flex-wrap gap-1.5">
        {(['off', 'translate', 'rotate'] as const).map((mode) => (
          <SecondaryButton
            key={mode}
            type="button"
            aria-pressed={props.gizmo === mode}
            disabled={mode !== 'off' && modeDisabled}
            title={
              mode === 'off'
                ? copy.off
                : mode === 'translate'
                  ? `${copy.move} — drag moves the object; stored geometry unchanged`
                  : `${copy.rotate} — drag rotates the object; stored geometry unchanged`
            }
            onClick={() => props.onGizmoChange(mode)}
            className={props.gizmo === mode ? '!border-[var(--accent)] !text-[var(--accent-ink)]' : ''}
          >
            {mode === 'off' ? copy.off : mode === 'translate' ? copy.move : copy.rotate}
          </SecondaryButton>
        ))}
        <SecondaryButton
          type="button"
          aria-pressed={props.gizmo === 'scale'}
          disabled={props.locked}
          title={`${copy.scaleMode} — numeric only, uniform-first; non-uniform rejected, zero/negative rejected, no auto-fit`}
          onClick={() => props.onGizmoChange('scale')}
          className={props.gizmo === 'scale' ? '!border-[var(--accent)] !text-[var(--accent-ink)]' : ''}
        >
          {copy.scaleMode}
        </SecondaryButton>
      </div>
      {/* Frame space: local vs world. Camera is never a frame. */}
      <div role="group" aria-label={`${copy.title} — Local/World`} className="mb-2 flex flex-wrap gap-1.5">
        {(['local', 'world'] as const).map((space) => (
          <SecondaryButton
            key={space}
            type="button"
            aria-pressed={props.space === space}
            title={space === 'local' ? 'Local — gizmo follows the object orientation' : 'World — gizmo follows the scene axes'}
            onClick={() => props.onSpaceChange(space)}
            className={props.space === space ? '!border-[var(--accent)] !text-[var(--accent-ink)]' : ''}
          >
            {space === 'local' ? copy.local : copy.world}
          </SecondaryButton>
        ))}
      </div>
      {/* Reset parts: pos / rot / scale / all. Each commits ONE history entry. */}
      <div role="group" aria-label={copy.resetAll} className="mb-2 flex flex-wrap gap-1.5">
        <SecondaryButton
          type="button"
          disabled={props.locked}
          title="Reset position to origin (commits one history entry)"
          onClick={() => props.onResetPart('position')}
        >
          {copy.resetPosition}
        </SecondaryButton>
        <SecondaryButton
          type="button"
          disabled={props.locked}
          title="Reset rotation to identity (commits one history entry)"
          onClick={() => props.onResetPart('rotation')}
        >
          {copy.resetRotation}
        </SecondaryButton>
        <SecondaryButton
          type="button"
          disabled={props.locked}
          title="Reset scale to 1 (commits one history entry)"
          onClick={() => props.onResetPart('scale')}
        >
          {copy.resetScale}
        </SecondaryButton>
        <SecondaryButton
          type="button"
          disabled={props.locked}
          title="Reset position, rotation and scale (commits one history entry)"
          onClick={() => props.onResetPart('all')}
        >
          {copy.resetAll}
        </SecondaryButton>
      </div>
      {/* Apply/cancel: preview is non-destructive; cancel restores exactly. Esc = cancel (host panel key handler). */}
      <div className="flex flex-wrap gap-1.5">
        <button
          type="button"
          disabled={!props.dirty || props.locked}
          title={props.dirty ? 'Commit the preview (one history entry)' : 'No uncommitted changes'}
          onClick={props.onApply}
          className={`${MIN_H} inline-flex items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)] disabled:opacity-50`}
        >
          {copy.apply}
        </button>
        <SecondaryButton
          type="button"
          disabled={!props.previewing}
          title="Discard the preview and restore the exact pre-preview transform (Esc)"
          onClick={props.onCancel}
        >
          {copy.cancel}
        </SecondaryButton>
      </div>
    </div>
  );
}
