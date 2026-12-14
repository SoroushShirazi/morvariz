"use client";
import { ArrowRight } from "lucide-react";
import { cn } from "@/lib/utils";
import type { ElementType, MouseEventHandler, ReactNode } from "react";

export type FlowButtonTone = "light" | "midnight-primary" | "midnight-ghost";

/**
 * FlowButton — pill CTA with a directional flow interaction: the idle arrow
 * slides out while a twin arrow slides in from the leading edge, the label
 * nudges aside, an ink circle blooms from the center, and the pill relaxes
 * from fully round to a 12px radius (with a press-down scale).
 *
 * Adaptation notes (interaction identical to the reference model):
 * - Inline-start/end logical properties drive the arrow flight, so RTL
 *   mirrors the motion (arrow enters from the right) while LTR stays
 *   pixel-identical to the reference; glyphs flip via `rtl:-scale-x-100`.
 * - Colors come from the `tone`: "light" is the verbatim reference look,
 *   the midnight tones restyle it for dark brand surfaces (arrows inherit
 *   the label color via `stroke-current` instead of hardcoded strokes).
 * - The bloom uses a transform scale (not width/height), so it covers any
 *   button width — including full-width sheet CTAs — without layout cost.
 * - Polymorphic `as` (e.g. react-router `Link` with `to`) so in-app
 *   navigation stays client-side; plain `href` renders a native anchor.
 */
export function FlowButton({
  text,
  tone = "light",
  className,
  as: Tag = "a",
  href,
  to,
  onClick,
  type,
}: {
  text: ReactNode;
  tone?: FlowButtonTone;
  className?: string;
  as?: ElementType;
  to?: string;
  href?: string;
  onClick?: MouseEventHandler;
  type?: string;
}) {
  const palette =
    tone === "midnight-primary"
      ? "border-transparent bg-[var(--m-cyan)] text-[#06263b] hover:text-white"
      : tone === "midnight-ghost"
        ? "border-[var(--m-night-line)] bg-transparent text-white hover:border-transparent hover:text-white"
        : "border-[#333333]/40 bg-transparent text-[#111111] hover:border-transparent hover:text-white";
  const bloom =
    tone === "midnight-primary"
      ? "bg-[#06263b]"
      : tone === "midnight-ghost"
        ? "bg-white/15"
        : "bg-[#111111]";

  return (
    <Tag
      href={href}
      to={to}
      onClick={onClick}
      type={type}
      className={cn(
        "group relative flex min-h-[44px] cursor-pointer items-center gap-1 overflow-hidden rounded-full border-[1.5px] px-8 py-3 text-sm font-semibold transition-all duration-[600ms] ease-[cubic-bezier(0.23,1,0.32,1)] hover:rounded-[12px] active:scale-[0.95]",
        palette,
        className,
      )}
    >
      {/* Incoming arrow: parked off the leading edge, docks at start-4. */}
      <ArrowRight
        aria-hidden
        className="absolute z-[9] h-4 w-4 fill-none stroke-current start-[-25%] transition-all duration-[800ms] ease-[cubic-bezier(0.34,1.56,0.64,1)] group-hover:start-4 rtl:-scale-x-100"
      />

      {/* Label: nudges away from the incoming arrow. */}
      <span className="relative z-[1] -translate-x-3 transition-all duration-[800ms] ease-out group-hover:translate-x-3 rtl:translate-x-3 rtl:group-hover:-translate-x-3">
        {text}
      </span>

      {/* Ink bloom from the center (transform scale: covers any width). */}
      <span
        aria-hidden
        className={cn(
          "absolute left-1/2 top-1/2 h-4 w-4 -translate-x-1/2 -translate-y-1/2 scale-0 rounded-full opacity-0 transition-all duration-[800ms] ease-[cubic-bezier(0.19,1,0.22,1)] group-hover:scale-[60] group-hover:opacity-100",
          bloom,
        )}
      />

      {/* Idle arrow: docked at the trailing edge, exits on hover. */}
      <ArrowRight
        aria-hidden
        className="absolute z-[9] h-4 w-4 fill-none stroke-current end-4 transition-all duration-[800ms] ease-[cubic-bezier(0.34,1.56,0.64,1)] group-hover:end-[-25%] rtl:-scale-x-100"
      />
    </Tag>
  );
}

export default FlowButton;
