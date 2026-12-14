import { useId } from 'react';
import { cn } from '@/lib/utils';

/**
 * CubeLoader — a translucent CAD-style cube, drawn with six CSS faces.
 *
 * Why a cube: every heavy surface in this product is a 3D model (studio, mesh
 * intelligence, precision measurement). A rotating wireframe cube reads as "a
 * model is loading" instead of the generic spinner, and it costs six divs —
 * no canvas, no WebGL context, no bundle weight.
 *
 * - Colour comes from `--cube-color` (falls back to the accent token), so the
 *   same component works on light surfaces, dark stages and the landing.
 * - The label is announced once via `role="status"`; the geometry is
 *   decorative.
 * - `prefers-reduced-motion`: the cube rests at a fixed three-quarter angle and
 *   only its opacity breathes, so nothing spins.
 */

const SIZES = {
  sm: '1.25rem',
  md: '2rem',
  lg: '3rem',
  xl: '4.5rem',
} as const;

export function CubeLoader({
  size = 'md',
  label,
  className,
  decorative = false,
}: {
  size?: keyof typeof SIZES;
  /** Announced once. Omit for purely decorative use inside a labelled region. */
  label?: string;
  className?: string;
  /** Hide from assistive tech (when a parent already announces the state). */
  decorative?: boolean;
}) {
  const id = useId().replace(/[^a-zA-Z0-9_-]/g, '');
  const faces = ['front', 'back', 'right', 'left', 'top', 'bottom'];

  return (
    <span
      className={cn('dl-cube', className)}
      style={{ ['--dl-cube-size' as string]: SIZES[size] }}
      role={decorative ? undefined : 'status'}
      aria-live={decorative ? undefined : 'polite'}
      aria-hidden={decorative ? true : undefined}
      aria-label={decorative ? undefined : label}
      data-slot="cube-loader"
      data-size={size}
    >
      <span aria-hidden="true" className="dl-cube-stage">
        <span className="dl-cube-inner">
          {faces.map((face) => (
            <span
              key={`${id}-${face}`}
              className={cn('dl-cube-face', `dl-cube-face-${face}`)}
            />
          ))}
        </span>
      </span>
      <span aria-hidden="true" className="dl-cube-glow" />
    </span>
  );
}

export default CubeLoader;
