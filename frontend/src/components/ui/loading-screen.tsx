import { useLang } from '../../i18n/lang';
import { cn } from '@/lib/utils';
import { CubeLoader } from './cube-loader';

/**
 * LoadingScreen — the deliberate loading state for whole surfaces.
 *
 * Three scopes use it:
 * - `boot`:  session restore / first paint, full viewport. The brand molar
 *            etches itself (one draw-on pass, then a slow construction ring)
 *            above the lockup — the very first paint already reads as the
 *            product, not a stray spinner.
 * - `route`: a lazy page chunk is loading inside the app shell. Fills the
 *            content column (the sidebar/topbar stay mounted) so the cube is
 *            optically centred instead of clinging to the top edge.
 *
 * It is intentionally different from `Loading`: that one is an inline row
 * affordance used inside cards, viewers and tool strips, where a 60vh block
 * would break the layout.
 *
 * The stack fades in after ~140ms of CSS delay, so a fast chunk swap does not
 * flash a loader. `prefers-reduced-motion` keeps the mark drawn and still and
 * drops the rail sweep — the label still communicates the state.
 *
 * The boot glyph is intentionally inlined (not imported from AuthFrame):
 * this module ships in the boot chunk, so it must not pull the
 * auth frame's router/UI chain with it.
 */

// Brand molar contour on its native 32 grid (the Morvariz pearl-cradling molar,
// shared with the header/landing marks); rendered with pathLength=100 so the
// CSS draw-on needs no measuring. Kept local: this file must not import the
// landing layer.
const BOOT_TOOTH =
  'M9.5 8.5C9.5 7 10.7 6 12.1 6.2C13.4 6.4 14 7.3 15 7.3H17C18 7.3 18.6 6.4 19.9 6.2C21.3 6 22.5 7 22.5 8.5C22.5 10.8 21.8 11.9 21.5 14C21.2 16.2 20.9 20.5 19.3 20.5C18 20.5 18.2 17.2 16 17.2C13.8 17.2 14 20.5 12.7 20.5C11.1 20.5 10.8 16.2 10.5 14C10.2 11.9 9.5 10.8 9.5 8.5Z';
export function LoadingScreen({
  variant = 'route',
  className,
}: {
  variant?: 'boot' | 'route';
  className?: string;
}) {
  const { t } = useLang();
  const boot = variant === 'boot';

  return (
    <div
      data-slot="loading-screen"
      data-variant={variant}
      role="status"
      aria-live="polite"
      aria-busy="true"
      className={cn('dl-loading-screen', boot ? 'dl-loading-boot' : 'dl-loading-route', className)}
    >
      <span className="dl-loading-stack">
        {boot ? (
          <span className="dl-boot-plate text-[var(--ink)]" aria-hidden="true">
            <svg viewBox="0 0 120 120" className="h-24 w-24" fill="none">
              <circle
                cx="60"
                cy="60"
                r="44"
                stroke="var(--border-strong)"
                strokeWidth="1"
                opacity="0.7"
              />
              <circle
                cx="60"
                cy="60"
                r="52"
                stroke="var(--accent)"
                strokeWidth="1"
                strokeDasharray="3 8"
                strokeLinecap="round"
                opacity="0.65"
                className="dl-boot-ring"
              />
              <g transform="translate(60 62) scale(4.4) translate(-15.6 -14.25)">
                <path
                  d={BOOT_TOOTH}
                  stroke="currentColor"
                  strokeWidth={2.2}
                  strokeLinejoin="round"
                  vectorEffect="non-scaling-stroke"
                />
              </g>
            </svg>
          </span>
        ) : null}
        {boot ? (
          <span className="flex items-center gap-2.5" aria-hidden="true">
            <span className="whitespace-nowrap text-[1.1rem] font-extrabold leading-none tracking-[-0.02em]">
              Morvariz
            </span>
          </span>
        ) : null}
        {boot ? null : <CubeLoader size="md" decorative />}
        <span className="dl-loading-label st-mute">{t.loading}</span>
        <span aria-hidden="true" className="dl-loading-rail">
          <span className="dl-loading-rail-fill" />
        </span>
      </span>
    </div>
  );
}

export default LoadingScreen;
