// ITEM 09 — numeric X/Y/Z + scale editor (presentational).
//
// RTL: coordinate inputs are never mirrored — dir="ltr" + .tnum always.
// Euler display: degrees, order R = Ry(yaw)·Rx(pitch) stated next to the
// fields; gimbal (|pitch| ≈ 90°) shows an explicit note, never a silent yaw.
// Scale: uniform-first numeric field; non-uniform/zero/negative rejected with
// the guarded message (measurement-invalidation warning for non-uniform).
// Keyboard: Enter commits, Escape reverts the draft field (per-input).

import { useState } from 'react';
import type { TransformAlignmentCopy } from './copy';
import type { TA_Transform } from './types';

export interface NumericEditorProps {
  copy: TransformAlignmentCopy;
  transform: TA_Transform;
  locked: boolean;
  /** Degrees display derived from the quaternion (with gimbal flag). */
  eulerDeg: { yawDeg: number; pitchDeg: number; gimbal: boolean };
  scaleError: string | null;
  onPosition: (axis: 'x' | 'y' | 'z', value: number) => void;
  onRotationDeg: (axis: 'yaw' | 'pitch', degrees: number) => void;
  onScale: (scale: number) => void;
}

function NumField({
  label,
  value,
  disabled,
  title,
  onCommit,
  onDraftChange,
}: {
  label: string;
  value: string;
  disabled?: boolean;
  title: string;
  onCommit: (raw: string) => void;
  onDraftChange?: (raw: string) => string | null;
}) {
  const [draft, setDraft] = useState<string | null>(null);
  return (
    <label className="block text-xs st-mute">
      <span dir="ltr">{label}</span>
      <input
        type="number"
        step="any"
        disabled={disabled}
        value={draft ?? value}
        title={title}
        dir="ltr"
        aria-label={label}
        onChange={(e) => {
          const err = onDraftChange?.(e.target.value);
          if (err !== null && err !== undefined) return;
          setDraft(e.target.value);
        }}
        onBlur={(e) => {
          setDraft(null);
          if (e.target.value.trim() === '') return;
          onCommit(e.target.value);
        }}
        onKeyDown={(e) => {
          if (e.key === 'Enter') (e.target as HTMLInputElement).blur();
          else if (e.key === 'Escape') setDraft(null);
        }}
        className="tnum mt-0.5 min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-2 text-xs"
      />
    </label>
  );
}

export function NumericEditor(props: NumericEditorProps) {
  const { copy, transform, eulerDeg } = props;
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <h3 className="mb-2 text-sm font-semibold">{copy.title}</h3>
      <div className="grid grid-cols-3 gap-1.5" role="group" aria-label="Position (model units)">
        {(['x', 'y', 'z'] as const).map((axis) => (
          <NumField
            key={axis}
            label={axis.toUpperCase()}
            value={transform.position[axis].toFixed(3)}
            disabled={props.locked}
            title={`Position ${axis} in model units — coords are never mirrored for RTL`}
            onCommit={(raw) => {
              const v = Number(raw);
              if (Number.isFinite(v)) props.onPosition(axis, v);
            }}
          />
        ))}
      </div>
      <p className="mt-1 text-[0.7rem] st-faint" dir="ltr">
        R = Ry(yaw) · Rx(pitch) — yaw applies last (world). Degrees.
      </p>
      <div className="mt-1.5 grid grid-cols-2 gap-1.5" role="group" aria-label="Rotation (degrees)">
        <NumField
          label="Yaw°"
          value={eulerDeg.yawDeg.toFixed(1)}
          disabled={props.locked}
          title="Yaw in degrees (display only; quaternion is authoritative)"
          onCommit={(raw) => {
            const v = Number(raw);
            if (Number.isFinite(v)) props.onRotationDeg('yaw', v);
          }}
        />
        <NumField
          label="Pitch°"
          value={eulerDeg.pitchDeg.toFixed(1)}
          disabled={props.locked}
          title="Pitch in degrees (display only; quaternion is authoritative)"
          onCommit={(raw) => {
            const v = Number(raw);
            if (Number.isFinite(v)) props.onRotationDeg('pitch', v);
          }}
        />
      </div>
      {eulerDeg.gimbal ? (
        <p role="status" className="mt-1 text-xs font-medium text-[var(--warn)]">
          Gimbal: pitch ≈ ±90° — displayed yaw is anchored and not meaningful.
        </p>
      ) : null}
      <div className="mt-1.5" role="group" aria-label={copy.scaleMode}>
        <NumField
          label="Scale ×"
          value={String(transform.scale)}
          disabled={props.locked}
          title="Uniform scale only — non-uniform is rejected (invalidates measurements); zero/negative rejected; no auto-fit"
          onCommit={(raw) => {
            const v = Number(raw);
            if (Number.isFinite(v)) props.onScale(v);
          }}
        />
        {props.scaleError ? (
          <p role="alert" className="mt-1 text-xs st-err">{props.scaleError}</p>
        ) : null}
      </div>
    </div>
  );
}
