import { cn } from '@/lib/utils';

/**
 * InkOrbit — the atmospheric layer behind the landing's 3D tooth.
 *
 * What it is: two slow, blurred ink plumes (one cyan, one clinical blue)
 * counter-rotating over a deep teal-black field, three tilted orbital rings and
 * a handful of orbiting particles that ride those rings. It reads as a model
 * floating inside a scan volume rather than a screenshot on a card — the
 * "ink orbit" look — and it is pure CSS transforms + masks: no canvas, no
 * WebGL context, no network.
 *
 * Rules:
 * - Everything here is decorative (`aria-hidden`); the tooth carries the only
 *   real label.
 * - `prefers-reduced-motion` freezes every rotation and keeps a static frame.
 * - Colours come from the night/cyan tokens, so the stage stays on-brand.
 */

const RINGS = [
  { size: 0.98, tilt: 74, rotate: 14, duration: 46, accent: 'var(--m-cyan)' },
  { size: 0.76, tilt: 79, rotate: -34, duration: 34, accent: 'var(--m-cyan)' },
  { size: 0.54, tilt: 66, rotate: 56, duration: 26, accent: '#3d7bff' },
] as const;

export function InkOrbit({ className }: { className?: string }) {
  return (
    <div
      aria-hidden="true"
      data-slot="ink-orbit"
      className={cn('pointer-events-none absolute inset-0 overflow-hidden', className)}
    >
      {/* Deep scan field. */}
      <div className="absolute inset-0 bg-[radial-gradient(120%_95%_at_50%_42%,#0a2133_0%,#061220_52%,#03080f_100%)]" />

      {/* Ink plumes: large, blurred conic sweeps, composited and counter-rotating. */}
      <div
        className="dl-orbit-ink absolute left-1/2 top-1/2 h-[125%] w-[125%]"
        style={{
          animationDuration: '38s',
          opacity: 0.5,
          background:
            'conic-gradient(from 200deg, transparent 0deg, rgb(94 234 212 / 0.30) 46deg, transparent 118deg, transparent 360deg)',
        }}
      />
      <div
        className="dl-orbit-ink absolute left-1/2 top-1/2 h-[102%] w-[102%]"
        style={{
          animationDuration: '54s',
          animationDirection: 'reverse',
          opacity: 0.45,
          background:
            'conic-gradient(from 20deg, transparent 0deg, rgb(61 123 255 / 0.34) 52deg, transparent 128deg, transparent 360deg)',
        }}
      />

      {/* Orbital plane. */}
      <div className="dl-orbit-stage absolute left-1/2 top-[55%] aspect-square w-[min(94%,44rem)] -translate-x-1/2 -translate-y-1/2">
        {RINGS.map((ring) => {
          const inset = `${(1 - ring.size) * 50}%`;
          return (
            <div
              key={ring.duration}
              className="absolute inset-0"
              style={{ transform: `rotateX(${ring.tilt}deg) rotateZ(${ring.rotate}deg)` }}
            >
              <div
                className="dl-orbit-ring"
                style={{
                  inset,
                  ['--orbit-accent' as string]: ring.accent,
                  animationDuration: `${ring.duration}s`,
                }}
              />
              <div
                className="dl-orbit-spinner"
                style={{ inset, animationDuration: `${ring.duration / 2.4}s` }}
              >
                <span className="dl-orbit-dot" style={{ background: ring.accent }} />
              </div>
            </div>
          );
        })}
      </div>

      {/* Ground glow: sells the "floating above a surface" read. */}
      <div className="absolute left-1/2 top-[60%] h-[30%] w-[46%] -translate-x-1/2 rounded-[50%] bg-[radial-gradient(closest-side,rgb(94_234_212/0.16),transparent_72%)] blur-2xl" />
    </div>
  );
}

export default InkOrbit;
