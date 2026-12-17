// ITEM 02 — Tooth Selection, STEP C: one tooth button (no fake anatomy).
//
// Renders an FDI number + localized kind/status text — never a tooth drawing, never an
// emoji. State is never color-only: every status pairs its tint with a visible text
// label and a distinct border style, and `aria-pressed` exposes selection to AT.
// 44×44px minimum target; visible focus via the global focus-visible ring; FDI code is
// an LTR island (`dir="ltr"`, `.tnum`) so RTL pages cannot mirror "16" into "61".

import type { KeyboardEvent } from 'react';
import type { ToothDescriptor, ToothNotation, ToothStatus } from './fdi';
import { toothNotation } from './fdi';

const STATUS_FRAME: Record<ToothStatus, string> = {
  anatomical: 'border-transparent hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]',
  inCase: 'border-[var(--accent)] bg-[var(--accent-soft)] hover:border-[var(--accent-ink)]',
  restoration: 'border-[var(--accent-ink)] bg-[var(--accent-soft)] hover:border-[var(--accent-ink)]',
  pendingDesign: 'border-dashed border-[var(--warn)] bg-[var(--warn-soft)] hover:border-[var(--warn)]',
  blocked: 'border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] hover:border-[var(--ink-3)]',
  invalid: 'border-[var(--err)] bg-[var(--err-soft)]',
};

const STATUS_RING: Record<ToothStatus, string> = {
  anatomical: '',
  inCase: '',
  restoration: 'shadow-[0_0_0_2px_var(--accent-ink)]',
  pendingDesign: '',
  blocked: '',
  invalid: 'shadow-[0_0_0_2px_var(--err)]',
};

export function ToothButton({
  tooth,
  kindLabel,
  status,
  statusLabel,
  selected,
  tabIndex,
  onSelect,
  onFocusCode,
  onHoverCode,
  onKeyNavigate,
  notation = 'fdi',
}: {
  tooth: ToothDescriptor;
  kindLabel: string;
  status: ToothStatus;
  /** Localized status text — always visible (no color-only states). */
  statusLabel: string;
  selected: boolean;
  tabIndex: number;
  onSelect: (code: string) => void;
  onFocusCode: (code: string) => void;
  onHoverCode: (code: string | null) => void;
  onKeyNavigate: (event: KeyboardEvent<HTMLButtonElement>, code: string) => void;
  /** Visible notation; the stored/announced canonical code remains FDI. */
  notation?: ToothNotation;
}) {
  const shown = toothNotation(tooth, notation);
  return (
    <button
      type="button"
      data-tooth={tooth.code}
      tabIndex={tabIndex}
      aria-pressed={selected}
      aria-label={`${shown} ${statusLabel}${notation === 'fdi' ? '' : ` · FDI ${tooth.code}`} · ${kindLabel}`}
      title={`${shown} · ${kindLabel} · ${statusLabel}`}
      onClick={() => onSelect(tooth.code)}
      onFocus={() => onFocusCode(tooth.code)}
      onMouseEnter={() => onHoverCode(tooth.code)}
      onMouseLeave={() => onHoverCode(null)}
      onKeyDown={(event) => {
        if (event.key === 'Enter' || event.key === ' ') {
          event.preventDefault();
          onSelect(tooth.code);
          return;
        }
        onKeyNavigate(event, tooth.code);
      }}
      className={`relative flex min-h-[44px] w-11 shrink-0 flex-col items-center justify-center gap-0.5 rounded-[var(--r-sm)] border px-0.5 py-1 transition-colors sm:w-12 ${
        STATUS_FRAME[status]
      } ${STATUS_RING[status]} ${
        selected ? 'border-[var(--craft)] bg-[var(--craft-soft)] shadow-[0_0_0_2px_var(--craft)]' : ''
      }`}
    >
      <bdi dir="ltr" className="tnum text-sm font-bold leading-none">
        {shown}
      </bdi>{' '}
      <span className="max-w-full truncate px-0.5 text-[0.6rem] font-semibold leading-tight st-mute">
        {statusLabel}
      </span>
    </button>
  );
}
