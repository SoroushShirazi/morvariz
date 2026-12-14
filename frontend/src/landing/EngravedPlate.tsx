// EngravedPlate: the "technical plate" illustration language shared by the
// marketing hero and the auth gateway — a copperplate-style molar figure drawn
// entirely in SVG from the brand tooth contour, hatch shading, caliper rules
// and plate registration marks.
//
// Two-colour discipline (like a real engraving): every stroke uses
// `currentColor` at layered opacities, so midnight surfaces print it in pale
// cyan and porcelain surfaces in deep teal with zero extra palette. No text,
// no numerals, no locale-sensitive marks — the figure is pure decoration
// (aria-hidden at every call site) and symmetric, so RTL needs no mirroring.
// Motion is one slow CSS ring rotation under `motion-safe` only; there is no
// JS, no scroll listener and no SMIL, so server render and reduced-motion stay
// static by construction.

import { useId } from 'react';

// Brand molar contour (upper first molar, stylized illustration) on a 32
// grid; rendered large with a non-scaling stroke so the line stays hairline.
// Symmetric about x = 15.6: broad crown with two cusp peaks and a central
// fossa flat, a cervical waist, then three roots — left, middle (longest),
// right — separated by sharp furcation V-notches and rounded tips.
const TOOTH =
  'M10 9.6C10 8.6 11 7.9 12.2 8C13 8.2 13.6 9.4 14.6 9.4H16.6C17.6 9.4 18.2 8.2 19 8C20.2 7.9 21.2 8.6 21.2 9.6C21.2 11.4 20.7 12.8 20 14C19.6 15.6 19.2 18.6 18.4 20C18.1 20.6 17.5 20.6 17.2 20C16.8 18.8 17 16.6 16.7 15.2C16.2 16.8 16.1 19 16 20.6C15.9 21.2 15.3 21.2 15.2 20.6C15.1 19 15 16.8 14.5 15.2C14.2 16.6 14.4 18.8 14 20C13.7 20.6 13.1 20.6 12.8 20C12 18.6 11.6 15.6 11.2 14C10.5 12.8 10 11.4 10 9.6Z';

export function MolarEngraving({ className = '' }: { className?: string }) {
  const uid = useId().replace(/:/g, '');
  const hatchId = `eng-hatch-${uid}`;
  const shadeId = `eng-shade-${uid}`;
  const clipId = `eng-clip-${uid}`;
  const maskId = `eng-mask-${uid}`;
  return (
    <svg
      aria-hidden
      focusable="false"
      viewBox="0 0 480 560"
      fill="none"
      className={className}
    >
      <defs>
        <pattern
          id={hatchId}
          width="8"
          height="8"
          patternUnits="userSpaceOnUse"
          patternTransform="rotate(45)"
        >
          <line x1="0" y1="0" x2="0" y2="8" stroke="currentColor" strokeWidth="1" />
        </pattern>
        <linearGradient id={shadeId} x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#000" />
          <stop offset="0.45" stopColor="#404040" />
          <stop offset="0.72" stopColor="#e8e8e8" />
          <stop offset="1" stopColor="#808080" />
        </linearGradient>
        <mask id={maskId}>
          <rect x="48" y="84" width="384" height="392" fill={`url(#${shadeId})`} />
        </mask>
        <clipPath id={clipId}>
          {/* Native tooth bbox ≈ x[10,21.2] y[8,21.2], center (15.6,14.6):
              scale 26 about the plate center for a ~340px figure. */}
          <g transform="translate(240 280) scale(26) translate(-15.6 -14.6)">
            <path d={TOOTH} />
          </g>
        </clipPath>
      </defs>

      {/* Plate frame: double hairline, symmetric. */}
      <rect x="10" y="10" width="460" height="540" stroke="currentColor" strokeWidth="1" opacity="0.5" />
      <rect x="22" y="22" width="436" height="516" stroke="currentColor" strokeWidth="1" opacity="0.28" />

      {/* Registration crosses at the four inner corners. */}
      <g stroke="currentColor" strokeWidth="1" opacity="0.65">
        <path d="M22 40v-18h18M458 40V22h-18M22 520v18h18M458 520v18h-18" />
      </g>

      {/* Construction ring around the crown: dashed, one slow rotation. */}
      <g className="motion-safe:animate-[spin_140s_linear_infinite] [transform-box:fill-box] [transform-origin:center]">
        <circle
          cx="240"
          cy="252"
          r="172"
          stroke="currentColor"
          strokeWidth="1"
          strokeDasharray="3 9"
          strokeLinecap="round"
          opacity="0.55"
        />
      </g>
      <circle cx="240" cy="252" r="196" stroke="currentColor" strokeWidth="1" opacity="0.22" />

      {/* Hatch shading, clipped to the tooth and graded across one flank. */}
      <g clipPath={`url(#${clipId})`} mask={`url(#${maskId})`} opacity="0.5">
        <rect x="48" y="84" width="384" height="392" fill={`url(#${hatchId})`} />
      </g>

      {/* The figure: outer contour + inner contour, scaled about the
          native bbox center (15.6,14.6). Inner anatomy (fossa fissure,
          cusp ridges, cervical line, root axes) sits in the same native
          space so it registers with the contour at any scale. */}
      <g transform="translate(240 280) scale(26) translate(-15.6 -14.6)">
        <path
          d={TOOTH}
          stroke="currentColor"
          strokeWidth="2"
          strokeLinejoin="round"
          vectorEffect="non-scaling-stroke"
          opacity="0.95"
        />
        <g transform="translate(15.6 14.6) scale(0.94) translate(-15.6 -14.6)">
          <path
            d={TOOTH}
            stroke="currentColor"
            strokeWidth="1.25"
            strokeLinejoin="round"
            vectorEffect="non-scaling-stroke"
            opacity="0.45"
          />
        </g>
        {/* Occlusal + cervical anatomy: central fossa fissure, paired cusp
            ridges, cervical (crown/root) junction curve, and three short
            root-axis canals — all symmetric about x = 15.6. */}
        <g
          stroke="currentColor"
          strokeWidth="1"
          strokeLinecap="round"
          vectorEffect="non-scaling-stroke"
          opacity="0.35"
        >
          <path d="M15.6 9.4V12" />
          <path d="M14.6 9.6C14.4 10.4 13.9 11.1 13.1 11.5" />
          <path d="M16.6 9.6C16.8 10.4 17.3 11.1 18.1 11.5" />
          <path d="M11.2 14C13 13.4 18.2 13.4 20 14" />
          <path d="M17.7 16.2C17.6 17.4 17.6 18.4 17.8 19.2" />
          <path d="M15.6 16.4V20" />
          <path d="M13.5 16.2C13.6 17.4 13.6 18.4 13.4 19.2" />
        </g>
      </g>

      {/* Calipers: crown width above, root depth below, flanks at the sides.
          Major stops at ends + center; minor ticks every 24px, symmetric
          about the plate center so no RTL mirroring is needed. */}
      <g stroke="currentColor" strokeWidth="1" opacity="0.6">
        <path d="M96 56h288M96 48v16M384 48v16M240 48v16" />
        <path d="M120 52v8M144 52v8M168 52v8M192 52v8M216 52v8M264 52v8M288 52v8M312 52v8M336 52v8M360 52v8" />
        <path d="M96 504h288M96 496v16M384 496v16M240 496v16" />
        <path d="M120 500v8M144 500v8M168 500v8M192 500v8M216 500v8M264 500v8M288 500v8M312 500v8M336 500v8M360 500v8" />
        <path d="M56 180v144M48 180h16M48 324h16M48 252h16" />
        <path d="M56 204h8M56 228h8M56 276h8M56 300h8" />
        <path d="M424 180v144M416 180h16M416 324h16M416 252h16" />
        <path d="M416 204h8M416 228h8M416 276h8M416 300h8" />
      </g>

      {/* Baseline rule with end stops + symmetric minor ticks. */}
      <g stroke="currentColor" strokeWidth="1" opacity="0.5">
        <path d="M120 452h240M120 446v12M360 446v12M240 448v8" />
        <path d="M144 449v6M168 449v6M192 449v6M216 449v6M264 449v6M288 449v6M312 449v6M336 449v6" />
      </g>
    </svg>
  );
}

/** Four plate registration corners for framing a stage panel. CSS-only,
 *  symmetric (no RTL mirroring needed), pointer-transparent by contract at the
 *  call site. */
export function PlateCorners({ className = '' }: { className?: string }) {
  const corner =
    'pointer-events-none absolute h-5 w-5 border-[var(--m-cyan)] opacity-70';
  return (
    <span aria-hidden className={`pointer-events-none absolute inset-3 ${className}`}>
      <span className={`${corner} left-0 top-0 border-l-2 border-t-2`} />
      <span className={`${corner} right-0 top-0 border-r-2 border-t-2`} />
      <span className={`${corner} bottom-0 left-0 border-b-2 border-l-2`} />
      <span className={`${corner} bottom-0 right-0 border-b-2 border-r-2`} />
    </span>
  );
}
