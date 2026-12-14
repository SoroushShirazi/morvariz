// SectionMotif: one shared lightweight SVG visual language for landing
// sections. aria-hidden, zero WebGL cost, symmetric so RTL needs no
// mirroring, inline-flex so it can never break layout or overflow. Motion is
// paint-level SMIL, used only where it earns attention (one orbiting
// satellite, two travelling dots, one ripple) and omitted entirely under
// prefers-reduced-motion; everything else is static.
// Meaning always lives in the HTML copy; the motif is a decorative chapter
// marker. Variants document their section job in 3D_LANDING_ART_DIRECTION.md.

import { useSyncExternalStore } from 'react';

const SHELL = 'pointer-events-none inline-flex h-10 w-10 shrink-0 items-center justify-center';

const REDUCED_QUERY = '(prefers-reduced-motion: reduce)';

function subscribeToReducedMotion(onChange: () => void): () => void {
  const query = window.matchMedia(REDUCED_QUERY);
  query.addEventListener('change', onChange);
  return () => query.removeEventListener('change', onChange);
}

/** Matches on the first client render, so SMIL never flashes for reduced-motion users. */
function useReducedMotion(): boolean {
  return useSyncExternalStore(
    subscribeToReducedMotion,
    () => window.matchMedia(REDUCED_QUERY).matches,
    () => false,
  );
}

export function SectionMotif({
  variant = 'layers',
}: {
  variant?: 'layers' | 'orbit' | 'stack' | 'grid' | 'cascade';
}) {
  const reduced = useReducedMotion();

  if (variant === 'orbit') {
    // Platform: nested orbits around a core, with two satellites in counter-motion.
    return (
      <span aria-hidden className={SHELL}>
        <svg viewBox="0 0 40 40" className="h-9 w-9 [transform:rotateX(60deg)_rotateZ(-10deg)]">
          <ellipse cx="20" cy="20" rx="16.5" ry="6" fill="none" stroke="var(--m-teal-mid)" strokeWidth="1.3" />
          <ellipse
            cx="20"
            cy="20"
            rx="10.5"
            ry="3.9"
            fill="none"
            stroke="var(--m-teal-mid)"
            strokeWidth="1"
            strokeDasharray="2.5 3"
            strokeLinecap="round"
            opacity="0.85"
          />
          <circle cx="20" cy="20" r="3.4" fill="var(--m-teal-soft)" stroke="var(--m-teal)" strokeWidth="1.3" />
          <circle cx="20" cy="20" r="1.1" fill="var(--m-teal-deep)" />
          <circle cx="36.5" cy="20" r="1.6" fill="var(--m-cyan)">
            {reduced ? null : (
              <animateMotion
                dur="9s"
                repeatCount="indefinite"
                path="M36.5 20 a16.5 6 0 1 0 -33 0 a16.5 6 0 1 0 33 0"
              />
            )}
          </circle>
          <circle cx="30.5" cy="20" r="1.1" fill="var(--m-teal)">
            {reduced ? null : (
              <animateMotion
                dur="14s"
                repeatCount="indefinite"
                path="M30.5 20 a10.5 3.9 0 1 1 -21 0 a10.5 3.9 0 1 1 21 0"
              />
            )}
          </circle>
        </svg>
      </span>
    );
  }

  if (variant === 'stack') {
    // Steps: three rails; a cyan dot travels the top rail. Bright palette only,
    // so the motif also reads on the dark security band.
    return (
      <span aria-hidden className={SHELL}>
        <svg viewBox="0 0 40 40" className="h-9 w-9">
          <rect x="7" y="9.5" width="26" height="5" rx="2.5" fill="none" stroke="var(--m-teal-mid)" strokeWidth="1.4" />
          <rect x="7" y="17.5" width="26" height="5" rx="2.5" fill="var(--m-teal-mid)" stroke="var(--m-teal-mid)" strokeWidth="1.4" />
          <rect x="7" y="25.5" width="26" height="5" rx="2.5" fill="none" stroke="var(--m-teal-mid)" strokeWidth="1.4" />
          <circle cx="13" cy="12" r="1.5" fill="var(--m-cyan)">
            {reduced ? null : (
              <animate
                attributeName="cx"
                values="13;27;13"
                dur="6s"
                repeatCount="indefinite"
                calcMode="spline"
                keySplines="0.4 0 0.2 1;0.4 0 0.2 1"
              />
            )}
          </circle>
        </svg>
      </span>
    );
  }

  if (variant === 'grid') {
    // Outcomes: a 3×3 dot grid with a soft outward ripple from the center
    // cell. Each ring is staggered a beat behind the inner one, so the mark
    // reads as one slow wave (7s) rather than nine dots blinking in unison.
    const pulse = (begin: string) =>
      reduced ? null : (
        <animate attributeName="opacity" values="0.5;1;0.5" dur="7s" begin={begin} repeatCount="indefinite" />
      );
    return (
      <span aria-hidden className={SHELL}>
        <svg viewBox="0 0 40 40" className="h-9 w-9">
          <g fill="var(--m-teal-mid)">
            {(
              [
                [12, 12],
                [28, 12],
                [12, 28],
                [28, 28],
              ] as const
            ).map(([x, y], index) => (
              <circle key={`${x}-${y}`} cx={x} cy={y} r="1.5" opacity="0.5">
                {pulse(`${1.8 + index * 0.3}s`)}
              </circle>
            ))}
            {(
              [
                [20, 12],
                [12, 20],
                [28, 20],
                [20, 28],
              ] as const
            ).map(([x, y], index) => (
              <circle key={`${x}-${y}`} cx={x} cy={y} r="1.9" opacity="0.8">
                {pulse(`${0.6 + index * 0.2}s`)}
              </circle>
            ))}
          </g>
          <rect x="16.4" y="16.4" width="7.2" height="7.2" rx="2.2" transform="rotate(45 20 20)" fill="var(--m-teal)" />
          <circle cx="20" cy="20" r="1.3" fill="var(--m-cyan)">
            {reduced ? null : (
              <animate
                attributeName="r"
                values="1.3;2;1.3"
                dur="7s"
                begin="0s"
                repeatCount="indefinite"
                calcMode="spline"
                keySplines="0.4 0 0.2 1;0.4 0 0.2 1"
              />
            )}
          </circle>
        </svg>
      </span>
    );
  }

  if (variant === 'cascade') {
    // Problems: three offset plates spilling down like a waterfall; one cyan
    // bead descends through them and returns. Alternating left/right offsets
    // keep the mark visually balanced, so RTL needs no mirroring.
    return (
      <span aria-hidden className={SHELL}>
        <svg viewBox="0 0 40 40" className="h-9 w-9">
          <polyline
            points="20 9.75 14.5 19.25 25.5 28.75"
            fill="none"
            stroke="var(--m-teal-mid)"
            strokeWidth="1"
            strokeDasharray="1.5 2.5"
            strokeLinecap="round"
            opacity="0.9"
          />
          <rect x="12.5" y="6" width="15" height="7.5" rx="3" fill="var(--m-teal)" opacity="0.92" />
          <rect
            x="7"
            y="15.5"
            width="15"
            height="7.5"
            rx="3"
            fill="var(--m-paper)"
            stroke="var(--m-teal-mid)"
            strokeWidth="1.2"
          />
          <rect
            x="18"
            y="25"
            width="15"
            height="7.5"
            rx="3"
            fill="var(--m-teal-soft)"
            stroke="var(--m-teal-mid)"
            strokeWidth="1.2"
          />
          <circle cx="20" cy="9.75" r="1.5" fill="var(--m-cyan)">
            {reduced ? null : (
              <>
                <animate
                  attributeName="cx"
                  values="20;14.5;25.5;14.5;20"
                  dur="8s"
                  repeatCount="indefinite"
                  calcMode="spline"
                  keySplines="0.4 0 0.2 1;0.4 0 0.2 1;0.4 0 0.2 1;0.4 0 0.2 1"
                />
                <animate
                  attributeName="cy"
                  values="9.75;19.25;28.75;19.25;9.75"
                  dur="8s"
                  repeatCount="indefinite"
                  calcMode="spline"
                  keySplines="0.4 0 0.2 1;0.4 0 0.2 1;0.4 0 0.2 1;0.4 0 0.2 1"
                />
              </>
            )}
          </circle>
        </svg>
      </span>
    );
  }

  // Layers (default): stacked records on a dashed specimen axis; the top
  // record's status dot breathes. The axis peeks through the two gaps
  // between the plates (top-bottom → middle-top, middle-bottom → bottom-top),
  // so the stack visibly threads on one line instead of floating free.
  return (
    <span aria-hidden className={SHELL}>
      <svg viewBox="0 0 40 40" className="h-9 w-9">
        <line
          x1="20"
          y1="15"
          x2="20"
          y2="25.5"
          stroke="var(--m-teal-mid)"
          strokeWidth="1"
          strokeDasharray="1.5 2.5"
          strokeLinecap="round"
        />
        <rect x="10.5" y="6.5" width="19" height="8.5" rx="3.6" fill="var(--m-teal)" opacity="0.92" />
        <rect
          x="8.5"
          y="16"
          width="23"
          height="8.5"
          rx="3.6"
          fill="var(--m-paper)"
          stroke="var(--m-teal-mid)"
          strokeWidth="1.2"
        />
        <rect
          x="10.5"
          y="25.5"
          width="19"
          height="8"
          rx="3.4"
          fill="var(--m-teal-soft)"
          stroke="var(--m-teal-mid)"
          strokeWidth="1.2"
        />
        <circle cx="20" cy="10.75" r="1.4" fill="var(--m-cyan)">
          {reduced ? null : <animate attributeName="opacity" values="0.55;1;0.55" dur="6s" repeatCount="indefinite" />}
        </circle>
      </svg>
    </span>
  );
}
