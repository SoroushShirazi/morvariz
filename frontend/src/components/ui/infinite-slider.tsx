import * as React from 'react';
import { cn } from '@/lib/utils';
import { useGsapLoop } from '../gsap/gsap';

/**
 * InfiniteSlider — seamless horizontal marquee (the "logo/status rail" pattern).
 *
 * Honest-content rule: pass real content (file-format chips, integration
 * statuses, workflow steps). Never pass invented partner logos.
 *
 * Seam math: the track holds exactly TWO identical groups and has no gap of its
 * own; the item gap lives *inside* each group. One group is therefore exactly
 * 50% of the track, so `translate3d(-50%)` lands on an identical frame with no
 * visible jump. (Putting the gap on the track instead would make half the track
 * `width + gap/2`, which jumps every loop.)
 *
 * - CSS-driven (compositor only), pauses on hover/focus-within.
 * - The duplicate group is `aria-hidden`, so screen readers hear each item once.
 * - Under `prefers-reduced-motion` the drift continues at 3x duration with no
 *   scrollbar (deliberate product decision: linear slow motion, no easing
 *   jolts, hover/focus still pauses).
 */
export function InfiniteSlider({
  children,
  gap = 24,
  speed = 40,
  reverse = false,
  className,
  ariaLabel,
}: {
  children: React.ReactNode;
  /** Gap between items in px. */
  gap?: number;
  /** Seconds for one full loop. Higher = slower. */
  speed?: number;
  reverse?: boolean;
  className?: string;
  ariaLabel?: string;
}) {
  const items = React.Children.toArray(children);
  const trackRef = React.useRef<HTMLDivElement | null>(null);
  // GSAP owns the loop (scroll-velocity reaction); the CSS keyframe version
  // stands down via [data-gs-driven]. Reduced motion skips the tween and the
  // CSS slow-drift exception (index.css) keeps the rail honest. The hook runs
  // unconditionally (empty children render nothing below).
  useGsapLoop(trackRef, { duration: speed, reverse });
  if (items.length === 0) return null;

  const groupStyle: React.CSSProperties = {
    gap: `${gap}px`,
    // The trailing gap belongs to the group's own width, so the seam between the
    // two copies is spaced exactly like the seam between items — and the group
    // is still precisely half the track. `padding-inline-end` keeps it correct
    // in RTL, where the second copy sits on the left.
    paddingInlineEnd: `${gap}px`,
  };

  return (
    <div
      data-slot="infinite-slider"
      data-gs-loop-host
      aria-label={ariaLabel}
      role={ariaLabel ? 'group' : undefined}
      className={cn('dl-slider relative w-full overflow-hidden', className)}
    >
      <div
        ref={trackRef}
        className="dl-slider-track flex w-max items-center"
        style={{ ['--dl-slider-duration' as string]: `${speed}s` }}
        data-reverse={reverse ? 'true' : undefined}
      >
        <div className="flex shrink-0 items-center" style={groupStyle}>
          {items.map((item, i) => (
            <React.Fragment key={i}>{item}</React.Fragment>
          ))}
        </div>
        <div aria-hidden="true" className="flex shrink-0 items-center" style={groupStyle}>
          {items.map((item, i) => (
            <React.Fragment key={`dup-${i}`}>{item}</React.Fragment>
          ))}
        </div>
      </div>
    </div>
  );
}

export default InfiniteSlider;
