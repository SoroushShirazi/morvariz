// ITEM 07 — measurement toolbar (contextual; working tools only).
//
// Only tools with in-repo math are enabled: distance, angle, polyline
// (straight-segment sum), aabb, area, section + surface-path (server reuse).
// Absent capabilities render DISABLED with a reason (never faked, never
// hidden without explanation). States: idle/selecting/preview/completing/
// editing/cancel. Esc cancels, Enter completes, Delete undoes the last point.
// 44px targets, keyboard-first, RTL-safe (coordinates LTR), reduced-motion
// safe (no animation here).

import { useMemo } from 'react';
import { Box, Delete, Ruler, Spline, Triangle, Undo2, X } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { ViewerToolLight, ViewerToolStrip, ViewerToolStripGroup } from '../../../studio/ViewerChrome';
import type { AbsentKind, SupportedKind, ToolSession } from './types';
import { makeMeasurementsCopy, type MeasurementsCopy } from './copy';

export interface MeasurementToolbarProps {
  tool: SupportedKind | null;
  session: ToolSession;
  canMeasure: boolean;
  snap: 'vertex' | 'edge' | 'surface' | 'none';
  pendingCount: number;
  previewText: string | null;
  onStart: (tool: SupportedKind) => void;
  onUndoPoint: () => void;
  onClearPoints: () => void;
  onComplete: () => void;
  onCancel: () => void;
  copy?: Partial<MeasurementsCopy>;
}

const WORKING: { id: SupportedKind; icon: typeof Ruler }[] = [
  { id: 'distance', icon: Ruler },
  { id: 'angle', icon: Triangle },
  { id: 'polyline', icon: Spline },
  { id: 'aabb', icon: Box },
  { id: 'area', icon: Box },
  { id: 'section', icon: Box },
  { id: 'surface-path', icon: Spline },
];

const ABSENT: { id: AbsentKind }[] = [
  { id: 'point-surface' },
  { id: 'surface-surface' },
  { id: 'geodesic' },
  { id: 'dihedral' },
  { id: 'radius-fit' },
  { id: 'curvature' },
  { id: 'volume' },
];

export function MeasurementToolbar({
  tool,
  session,
  canMeasure,
  snap,
  pendingCount,
  previewText,
  onStart,
  onUndoPoint,
  onClearPoints,
  onComplete,
  onCancel,
  copy: copyOverride,
}: MeasurementToolbarProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMeasurementsCopy(t), ...copyOverride }), [t, copyOverride]);
  const labelFor = (id: SupportedKind): string =>
    id === 'distance' ? copy.distance
    : id === 'angle' ? copy.angle
    : id === 'polyline' ? copy.polyline
    : id === 'aabb' ? copy.bounds
    : id === 'area' ? copy.area
    : id === 'section' ? copy.section
    : copy.surfacePath;

  function onKeyDown(event: React.KeyboardEvent) {
    if (event.key === 'Escape') { event.preventDefault(); onCancel(); }
    else if (event.key === 'Enter' && session === 'preview') { event.preventDefault(); onComplete(); }
    else if ((event.key === 'Delete' || event.key === 'Backspace') && pendingCount > 0) {
      event.preventDefault(); onUndoPoint();
    }
  }

  const snapText =
    snap === 'vertex' ? 'vertex' : snap === 'edge' ? 'edge' : snap === 'surface' ? 'surface' : '—';

  return (
    <div onKeyDown={onKeyDown}>
      <ViewerToolStrip label={copy.title}>
        <ViewerToolStripGroup>
          {WORKING.map(({ id, icon }) => (
            <ViewerToolLight
              key={id}
              icon={icon}
              label={labelFor(id)}
              active={tool === id}
              disabled={!canMeasure}
              onClick={() => onStart(id)}
            />
          ))}
        </ViewerToolStripGroup>
        <ViewerToolStripGroup>
          {ABSENT.map(({ id }) => (
            <ViewerToolLight
              key={id}
              icon={X}
              label={id}
              disabled
              onClick={() => undefined}
            />
          ))}
        </ViewerToolStripGroup>
        <ViewerToolStripGroup>
          <ViewerToolLight icon={Undo2} label={copy.undoPoint} disabled={pendingCount === 0} onClick={onUndoPoint} />
          <ViewerToolLight icon={Delete} label={copy.clearPoints} disabled={pendingCount === 0} onClick={onClearPoints} />
          <ViewerToolLight icon={X} label={copy.cancel} disabled={session === 'idle'} onClick={onCancel} />
        </ViewerToolStripGroup>
      </ViewerToolStrip>
      <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-xs st-mute" role="status" aria-live="polite">
        <span className="tnum" dir="ltr">snap: {snapText}</span>
        <span aria-hidden>·</span>
        <span>{session}</span>
        {tool ? (
          <>
            <span aria-hidden>·</span>
            <span>{labelFor(tool)}</span>
          </>
        ) : null}
        {previewText ? (
          <span className="tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5" dir="ltr">
            {previewText}
          </span>
        ) : null}
      </div>
      <p className="mt-1 text-[0.68rem] st-faint">{copy.unavailableTitle}: {copy.unavailableBody}</p>
    </div>
  );
}
