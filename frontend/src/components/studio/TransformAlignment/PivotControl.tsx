// ITEM 09 — pivot selector (presentational).
//
// origin | center | bbox | user. Switching pivots never moves the mesh: the
// host applies pivotPreservingOffset (see pivot.ts) so the world appearance
// is identical. The mesh buffer is never rewritten. Custom point is an
// explicit model-space X/Y/Z triple, dir="ltr", never invented.

import { useState } from 'react';
import { SecondaryButton } from '../../ui';
import type { TransformAlignmentCopy } from './copy';
import type { TA_Pivot, TA_Vec3 } from './types';

export interface PivotControlProps {
  copy: TransformAlignmentCopy;
  pivot: TA_Pivot;
  locked: boolean;
  onChange: (pivot: TA_Pivot) => void;
}

const KINDS: TA_Pivot['kind'][] = ['origin', 'center', 'bbox', 'user'];

export function PivotControl({ copy, pivot, locked, onChange }: PivotControlProps) {
  const [draft, setDraft] = useState<TA_Vec3>({ ...(pivot.point ?? { x: 0, y: 0, z: 0 }) });
  const labelOf = (kind: TA_Pivot['kind']) =>
    kind === 'origin' ? copy.pivotOrigin
    : kind === 'center' ? copy.pivotCenter
    : kind === 'bbox' ? copy.pivotBbox
    : copy.pivotUser;
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <h3 className="mb-2 text-sm font-semibold">{copy.pivot}</h3>
      <div role="group" aria-label={copy.pivot} className="flex flex-wrap gap-1.5">
        {KINDS.map((kind) => (
          <SecondaryButton
            key={kind}
            type="button"
            aria-pressed={pivot.kind === kind}
            disabled={locked}
            title={
              kind === 'origin'
                ? 'Mesh-local origin (0,0,0)'
                : kind === 'center'
                  ? 'Centroid of the sampled points (recalculated, never cached)'
                  : kind === 'bbox'
                    ? 'Bounding-box center (recalculated from state)'
                    : 'Explicit operator point — position compensates so the mesh never jumps'
            }
            onClick={() =>
              onChange(kind === 'user' ? { kind, point: { ...draft } } : { kind })
            }
            className={pivot.kind === kind ? '!border-[var(--accent)] !text-[var(--accent-ink)]' : ''}
          >
            {labelOf(kind)}
          </SecondaryButton>
        ))}
      </div>
      {pivot.kind === 'user' ? (
        <div className="mt-2 grid grid-cols-3 gap-1.5" role="group" aria-label={copy.pivotUser}>
          {(['x', 'y', 'z'] as const).map((axis) => (
            <label key={axis} className="block text-xs st-mute">
              <span dir="ltr">{axis.toUpperCase()}</span>
              <input
                type="number"
                step="any"
                disabled={locked}
                value={Number.isFinite(draft[axis]) ? draft[axis] : 0}
                dir="ltr"
                aria-label={`pivot ${axis}`}
                onChange={(e) => {
                  const v = Number(e.target.value);
                  if (!Number.isFinite(v)) return;
                  const next = { ...draft, [axis]: v };
                  setDraft(next);
                  onChange({ kind: 'user', point: next });
                }}
                onKeyDown={(e) => {
                  if (e.key === 'Escape') setDraft({ ...(pivot.point ?? { x: 0, y: 0, z: 0 }) });
                }}
                className="tnum mt-0.5 min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-2 text-xs"
              />
            </label>
          ))}
        </div>
      ) : null}
    </div>
  );
}
