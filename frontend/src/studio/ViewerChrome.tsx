// Shared viewer chrome for the 3D surfaces (Studio, Design, Mesh Intelligence,
// Precision Measurement, Model Comparison, CAD/CAM preview).
// Presentation only: this module owns the dark stage frame, floating tool pills,
// readout chips and the empty/failure panel. Camera, geometry and renderer state
// stay in ModelViewport and the pages that own them.
import type { ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import {
  ArrowRight, ArrowUp, Box, Grid3x3, Maximize2, Minimize2, RotateCcw, Scan, ScanLine, Square,
} from 'lucide-react';
import { cn } from '@/lib/utils';

/** Icon set shared by the viewer toolbars so the same action always reads alike. */
export const VIEWER_ICONS = {
  fit: Scan,
  frame: Square,
  front: Square,
  top: ArrowUp,
  side: ArrowRight,
  iso: Box,
  wireframe: ScanLine,
  grid: Grid3x3,
  box: Box,
  reset: RotateCcw,
  fullscreen: Maximize2,
  exitFullscreen: Minimize2,
} satisfies Record<string, LucideIcon>;

/**
 * Dark stage: rounded canvas with a hairline inner edge and a raised shadow so
 * the viewport reads as a device rather than a plain bordered box.
 */
export function ViewerFrame({
  children,
  toolbar,
  footer,
  className,
  label,
}: {
  children: ReactNode;
  toolbar?: ReactNode;
  footer?: ReactNode;
  className?: string;
  label?: string;
}) {
  return (
    <div
      aria-label={label}
      className={cn(
        'relative isolate overflow-hidden rounded-[var(--r-lg)] border border-[#24313f] bg-[#0b0f14]',
        'shadow-[0_18px_40px_-28px_rgb(4_8_14/0.9),inset_0_1px_0_0_rgb(255_255_255/0.06)]',
        'before:pointer-events-none before:absolute before:inset-0 before:z-10 before:rounded-[inherit] before:ring-1 before:ring-inset before:ring-white/[0.055]',
        className,
      )}
    >
      {toolbar}
      {children}
      {footer ? (
        <div className="relative z-20 flex flex-wrap items-center gap-x-2 gap-y-1 border-t border-white/[0.07] bg-[#090d12]/95 px-3 py-1.5 text-[0.66rem] text-white/60">
          {footer}
        </div>
      ) : null}
    </div>
  );
}

/**
 * One pill cluster. Toolbars float over the canvas (pointer passes through the
 * gaps) so the model keeps the full stage; each group is its own glass pill.
 */
export function ViewerToolbar({
  label,
  children,
  className,
}: {
  label: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <div
      role="group"
      aria-label={label}
      className={cn(
        'pointer-events-none absolute inset-x-0 top-0 z-20 flex max-w-full min-w-0 flex-wrap items-start gap-1.5 p-2',
        className,
      )}
    >
      {children}
    </div>
  );
}

export function ViewerToolGroup({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <div
      className={cn(
        'pointer-events-auto flex max-w-full min-w-0 flex-wrap items-center gap-1 rounded-[var(--r-md)] border border-white/10',
        'bg-[#0c1218]/85 p-1 shadow-[0_10px_28px_-14px_rgb(0_0_0/0.9)] backdrop-blur-md',
        className,
      )}
    >
      {children}
    </div>
  );
}

/**
 * Icon + label control. 44px minimum height, accent-tinted when pressed.
 */
export function ViewerTool({
  icon: Icon,
  label,
  title,
  active = false,
  disabled = false,
  onClick,
}: {
  icon: LucideIcon;
  label: string;
  title?: string;
  active?: boolean;
  disabled?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      title={title ?? label}
      aria-pressed={active}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        'inline-flex min-h-[44px] shrink-0 items-center gap-1.5 whitespace-nowrap rounded-[var(--r-pill)] px-2.5 text-[0.72rem] font-semibold',
        'text-white/70 transition-colors duration-[var(--dur-micro)] outline-none',
        'hover:bg-white/10 hover:text-white focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[#0b0f14]',
        'disabled:pointer-events-none disabled:opacity-45',
        active && 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[0_8px_18px_-10px_var(--accent)] hover:bg-[var(--accent)]',
      )}
    >
      <Icon aria-hidden className="h-3.5 w-3.5 shrink-0" />
      <span>{label}</span>
    </button>
  );
}

/** Non-floating variant for page toolbars that sit above the stage. */
export function ViewerToolStrip({
  label,
  children,
  className,
  scrollable = false,
}: {
  label: string;
  children: ReactNode;
  className?: string;
  /** Below lg: one swipeable, keyboard-scrollable row of groups instead of a multi-row wrap. */
  scrollable?: boolean;
}) {
  return (
    <div
      role="group"
      aria-label={label}
      tabIndex={scrollable ? 0 : undefined}
      className={cn(
        'flex max-w-full min-w-0 items-center gap-1.5',
        scrollable
          ? 'flex-nowrap overflow-x-auto overscroll-x-contain py-1 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden lg:flex-wrap lg:overflow-x-visible lg:overflow-y-visible lg:py-0'
          : 'flex-wrap',
        className,
      )}
    >
      {children}
    </div>
  );
}

export function ViewerToolStripGroup({
  children,
  className,
  noWrap = false,
}: {
  children: ReactNode;
  className?: string;
  /** Keep this group on one line inside a scrollable strip below lg; wraps again on desktop. */
  noWrap?: boolean;
}) {
  return (
    <div
      className={cn(
        'flex items-center gap-1 rounded-[var(--r-md)] border border-[var(--border)]',
        'bg-[var(--surface-tint)] p-1 shadow-[var(--shadow-1)]',
        noWrap
          ? 'flex-nowrap shrink-0 lg:flex-wrap lg:shrink'
          : 'flex-wrap',
        className,
      )}
    >
      {children}
    </div>
  );
}

/** Light-surface tool: same 44px target, token-driven accent tint. */
export function ViewerToolLight({
  icon: Icon,
  label,
  title,
  active = false,
  disabled = false,
  onClick,
  className,
}: {
  icon: LucideIcon;
  label: string;
  title?: string;
  active?: boolean;
  disabled?: boolean;
  onClick: () => void;
  className?: string;
}) {
  return (
    <button
      type="button"
      title={title ?? label}
      aria-pressed={active}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        'inline-flex min-h-[44px] shrink-0 items-center gap-1.5 whitespace-nowrap rounded-[var(--r-pill)] px-2.5 text-[0.72rem] font-semibold',
        'text-[var(--ink-2)] transition-colors duration-[var(--dur-micro)] outline-none',
        'hover:bg-[var(--surface)] hover:text-[var(--ink)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]',
        'disabled:pointer-events-none disabled:opacity-45',
        active && 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[0_8px_18px_-10px_var(--accent)] hover:bg-[var(--accent)] hover:text-[var(--on-accent)]',
        className,
      )}
    >
      <Icon aria-hidden className="h-3.5 w-3.5 shrink-0" />
      <span>{label}</span>
    </button>
  );
}

export type ViewerReadoutTone = 'default' | 'ok' | 'warn' | 'err' | 'info';

const READOUT_TONE: Record<ViewerReadoutTone, string> = {
  default: 'border-white/10 bg-[#0c1218]/85 text-white',
  ok: 'border-[var(--ok)]/40 bg-[#0c1218]/90 text-[var(--ok)]',
  warn: 'border-[var(--warn)]/40 bg-[#0c1218]/90 text-[var(--warn)]',
  err: 'border-[var(--err)]/40 bg-[#0c1218]/90 text-[var(--err)]',
  info: 'border-[var(--accent)]/40 bg-[#0c1218]/90 text-[var(--accent)]',
};

/**
 * Measurement / statistics chip. Monospace, tabular figures, explicit unit so a
 * number is never mistaken for a different coordinate space.
 */
export function ViewerReadout({
  label,
  value,
  unit,
  tone = 'default',
  className,
}: {
  label: string;
  value: ReactNode;
  unit?: string;
  tone?: ViewerReadoutTone;
  className?: string;
}) {
  return (
    <span
      className={cn(
        'inline-flex min-h-[28px] max-w-full flex-wrap items-baseline gap-x-1.5 gap-y-0.5 rounded-[var(--r-pill)] border px-2.5 py-1',
        'font-mono text-[0.7rem] tabular-nums leading-tight backdrop-blur-md',
        READOUT_TONE[tone],
        className,
      )}
    >
      <span className="text-[0.6rem] font-semibold uppercase tracking-[0.08em] text-white/60">{label}</span>
      <span className="min-w-0 break-words font-semibold">{value}</span>
      {unit ? <span className="text-[0.62rem] font-medium text-white/65">{unit}</span> : null}
    </span>
  );
}

/** Light-surface readout for page panels (history rows, saved measurements). */
export function DataReadout({
  label,
  value,
  unit,
  className,
}: {
  label?: string;
  value: ReactNode;
  unit?: string;
  className?: string;
}) {
  return (
    <span
      className={cn(
        'inline-flex min-h-[26px] max-w-full flex-wrap items-baseline gap-x-1.5 gap-y-0.5 rounded-[var(--r-pill)] border border-[var(--border)]',
        'bg-[var(--surface-tint)] px-2.5 py-1 font-mono text-[0.7rem] tabular-nums leading-tight text-[var(--ink)]',
        className,
      )}
    >
      {label ? <span className="text-[0.6rem] font-semibold uppercase tracking-[0.08em] st-faint">{label}</span> : null}
      <span className="min-w-0 break-words font-semibold">{value}</span>
      {unit ? <span className="text-[0.62rem] font-medium st-faint">{unit}</span> : null}
    </span>
  );
}

/**
 * Centered "no model" panel for the dark stage. Always offers the next action
 * (retry / pick a file / load a sample) instead of a dead sentence.
 */
export function ViewerEmpty({
  icon: Icon,
  title,
  body,
  detail,
  actions,
  tone = 'neutral',
}: {
  icon: LucideIcon;
  title: string;
  body: string;
  detail?: string;
  actions?: ReactNode;
  tone?: 'neutral' | 'err';
}) {
  return (
    <div className="absolute inset-0 z-10 flex items-center justify-center overflow-hidden p-2 sm:p-6">
      <div
        tabIndex={0}
        className={cn(
          'flex max-h-full w-full max-w-sm flex-col items-center gap-1.5 overflow-auto overscroll-contain rounded-[var(--r-lg)] border p-4 text-center sm:gap-2 sm:p-5',
          'bg-[#0d141c]/92 shadow-[0_20px_50px_-30px_rgb(0_0_0/1)] backdrop-blur-md',
          tone === 'err' ? 'border-[var(--err)]/45' : 'border-white/10',
        )}
      >
        <span
          className={cn(
            'grid h-11 w-11 place-items-center rounded-[var(--r-md)] border',
            tone === 'err'
              ? 'border-[var(--err)]/40 bg-[var(--err)]/10 text-[var(--err)]'
              : 'border-white/10 bg-white/[0.04] text-white/70',
          )}
        >
          <Icon aria-hidden className="h-5 w-5" />
        </span>
        <p className="text-sm font-semibold text-white">{title}</p>
        <p className="max-w-xs text-xs leading-relaxed text-white/70">{body}</p>
        {detail ? (
          <p className="max-w-xs break-words font-mono text-[0.66rem] tabular-nums text-white/65" dir="ltr">
            {detail}
          </p>
        ) : null}
        {actions ? <div className="mt-1 flex flex-wrap items-center justify-center gap-1.5">{actions}</div> : null}
      </div>
    </div>
  );
}

/** Dark-surface button used inside ViewerEmpty actions. */
export function ViewerAction({
  icon: Icon,
  label,
  primary = false,
  onClick,
}: {
  icon?: LucideIcon;
  label: string;
  primary?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={cn(
        'inline-flex min-h-[44px] max-w-full items-center justify-center gap-1.5 rounded-[var(--r-pill)] border px-3 text-center text-xs font-semibold transition-colors',
        primary
          ? 'border-transparent bg-[var(--accent)] text-[var(--on-accent)] hover:brightness-110'
          : 'border-white/15 bg-white/[0.03] text-white/80 hover:border-white/30 hover:bg-white/10 hover:text-white',
      )}
    >
      {Icon ? <Icon aria-hidden className="h-3.5 w-3.5 shrink-0" /> : null}
      {label}
    </button>
  );
}

/** Dark-surface status line used under the stage. */
export function ViewerStatusLine({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <p
      className={cn(
        'flex flex-wrap items-center gap-x-2 gap-y-1 font-mono text-[0.66rem] tabular-nums text-white/55',
        className,
      )}
    >
      {children}
    </p>
  );
}
