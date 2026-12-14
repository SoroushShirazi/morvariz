import * as React from 'react';
import { motion, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { cn } from '@/lib/utils';

/**
 * InversionCircleScroll — a scroll-driven circular "inversion" reveal.
 *
 * A second, color-inverted layer of the same content is clipped by a circle
 * whose radius grows as the section scrolls into view. It reads as the page
 * flipping polarity inside a lens — modern, but still content-first: both
 * layers are the same markup, so text stays selectable and accessible.
 *
 * - Falls back to the base layer only under `prefers-reduced-motion`.
 * - The inverted layer is `aria-hidden` so the copy is announced once.
 */
export function InversionCircleScroll({
  children,
  className,
  /** Extra CSS classes for the inverted (revealed) layer. */
  invertedClassName,
  label,
}: {
  children: React.ReactNode;
  className?: string;
  invertedClassName?: string;
  label?: string;
}) {
  const ref = React.useRef<HTMLDivElement | null>(null);
  const reduce = useReducedMotion();
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'center 0.4'] });
  const radius = useTransform(scrollYProgress, [0, 1], ['0%', '160%']);
  const clipPath = useTransform(radius, (r) => `circle(${r} at 50% 50%)`);
  const inner = useTransform(scrollYProgress, [0, 1], [0.98, 1]);
  const opacity = useTransform(scrollYProgress, [0, 0.25], [0.92, 1]);

  return (
    <div ref={ref} aria-label={label} role={label ? 'group' : undefined} data-slot="inversion-circle" className={cn('relative isolate overflow-hidden', className)}>
      {/* Base layer */}
      <motion.div style={reduce ? undefined : { scale: inner, opacity }}>{children}</motion.div>

      {/* Inverted lens layer: same content, polarity flipped, clipped by the circle */}
      {reduce ? null : (
        <motion.div
          aria-hidden="true"
          style={{ clipPath }}
          className={cn(
            'pointer-events-none absolute inset-0 [&_*]:!text-[var(--bg)]',
            invertedClassName ?? 'bg-[var(--ink)]',
          )}
        >
          <div className="pointer-events-none select-none">{children}</div>
        </motion.div>
      )}
    </div>
  );
}

export default InversionCircleScroll;
