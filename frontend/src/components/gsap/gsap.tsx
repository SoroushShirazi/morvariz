/**
 * GSAP motion toolkit — the app's second motion engine, used where the
 * motion/react + CSS stack has no equivalent:
 *
 * - `useGsapRevealRoot`: scroll-batch reveals for static grids (one
 *   ScrollTrigger batch per container instead of per-card observers).
 * - `useGsapLoop`: seamless infinite rails with scroll-velocity reaction
 *   (CSS marquees can't read scroll velocity).
 * - `useGsapEntrance`: mount choreography for route views and auth cards.
 * - `useGsapCountUp` / `GsapCount`: ticker-driven numbers that land exactly.
 *
 * Rules (non-negotiable):
 * - Every hook no-ops under `prefers-reduced-motion` and renders the final
 *   state immediately — GSAP writes inline styles, which the global CSS
 *   kill-switch cannot neutralize, so the guard lives here.
 * - Only transform/opacity are animated (compositor only, RTL-neutral —
 *   never physical x offsets that would need mirroring).
 * - All triggers/tweens are created inside `gsap.context` and reverted on
 *   unmount, so StrictMode double-mounts and HMR never leak ScrollTriggers.
 */

import { useLayoutEffect, useRef, useState } from "react";
import type { RefObject } from "react";
import gsap from "gsap";
import { ScrollTrigger } from "gsap/ScrollTrigger";

let registered = false;
function ensureGsap() {
  if (!registered) {
    gsap.registerPlugin(ScrollTrigger);
    ScrollTrigger.config({ ignoreMobileResize: true });
    registered = true;
  }
}

export function useGsapReducedMotion(): boolean {
  const [reduced, setReduced] = useState(
    () =>
      typeof window !== "undefined" &&
      window.matchMedia("(prefers-reduced-motion: reduce)").matches,
  );
  useLayoutEffect(() => {
    const mq = window.matchMedia("(prefers-reduced-motion: reduce)");
    const onChange = () => setReduced(mq.matches);
    mq.addEventListener("change", onChange);
    onChange();
    return () => mq.removeEventListener("change", onChange);
  }, []);
  return reduced;
}

/**
 * Batch reveal for `[data-gs-reveal]` descendants: they rise once into view
 * with a short stagger. Attach the returned ref to a grid/list container.
 * Reduced motion renders everything in its final state (no triggers).
 */
export function useGsapRevealRoot<T extends HTMLElement>(): RefObject<T | null> {
  const ref = useRef<T | null>(null);
  const reduce = useGsapReducedMotion();
  useLayoutEffect(() => {
    const root = ref.current;
    if (!root || reduce) return;
    ensureGsap();
    const items = root.querySelectorAll("[data-gs-reveal]");
    if (items.length === 0) return;
    const ctx = gsap.context(() => {
      gsap.set(items, { opacity: 0, y: 18 });
      ScrollTrigger.batch(items, {
        start: "top 90%",
        once: true,
        onEnter: (els) =>
          gsap.to(els, {
            opacity: 1,
            y: 0,
            duration: 0.6,
            ease: "power3.out",
            stagger: 0.07,
            overwrite: true,
          }),
      });
    }, root);
    return () => ctx.revert();
  }, [reduce]);
  return ref;
}

interface GsLoopOptions {
  /** Seconds per loop. Higher = slower. */
  duration?: number;
  /** React to scroll velocity (timeScale boost, decays back to 1). */
  velocity?: boolean;
  /** Play the loop backwards. */
  reverse?: boolean;
}

/**
 * Seamless infinite rail: drives `xPercent` 0 → -50 (or the reverse) on a
 * track that holds exactly two identical halves, so the loop point lands on
 * an identical frame. Marks the track `data-gs-driven` so the CSS keyframe
 * version stands down (never double-driven). Hover/focus-within pauses;
 * reduced motion skips the tween entirely (CSS provides the slow drift).
 */
export function useGsapLoop(
  trackRef: RefObject<HTMLElement | null>,
  { duration = 40, velocity = true, reverse = false }: GsLoopOptions = {},
) {
  const reduce = useGsapReducedMotion();
  useLayoutEffect(() => {
    const el = trackRef.current;
    if (!el || reduce) return;
    ensureGsap();
    el.setAttribute("data-gs-driven", "");
    const tween = gsap.fromTo(
      el,
      { xPercent: reverse ? -50 : 0 },
      {
        xPercent: reverse ? 0 : -50,
        duration,
        ease: "none",
        repeat: -1,
      },
    );
    const host =
      el.closest("[data-gs-loop-host]") ?? el.parentElement ?? undefined;
    const pause = () => tween.pause();
    const play = () => tween.play();
    host?.addEventListener("pointerenter", pause);
    host?.addEventListener("pointerleave", play);
    host?.addEventListener("focusin", pause);
    host?.addEventListener("focusout", play);

    let trigger: ScrollTrigger | undefined;
    let lastBoost = 0;
    let unticker: (() => void) | undefined;
    if (velocity) {
      const decay = () => {
        if (performance.now() - lastBoost > 160) {
          gsap.to(tween, { timeScale: 1, duration: 0.6, overwrite: "auto" });
        }
      };
      gsap.ticker.add(decay);
      trigger = ScrollTrigger.create({
        start: 0,
        end: "max",
        onUpdate: (self) => {
          lastBoost = performance.now();
          const boost = Math.min(3.5, 1 + Math.abs(self.getVelocity()) / 2600);
          gsap.to(tween, { timeScale: boost, duration: 0.3, overwrite: "auto" });
        },
      });
      unticker = () => gsap.ticker.remove(decay);
    }
    return () => {
      host?.removeEventListener("pointerenter", pause);
      host?.removeEventListener("pointerleave", play);
      host?.removeEventListener("focusin", pause);
      host?.removeEventListener("focusout", play);
      tween.kill();
      trigger?.kill();
      unticker?.();
      el.removeAttribute("data-gs-driven");
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [reduce, duration, velocity, reverse]);
}

/**
 * Mount choreography for route views and cards: fades/slides in once the
 * keyed view mounts. Re-run by changing `viewKey` (e.g. the route path).
 * Reduced motion renders the final state with no tween.
 */
export function useGsapEntrance<T extends HTMLElement>(viewKey: string): RefObject<T | null> {
  const ref = useRef<T | null>(null);
  const reduce = useGsapReducedMotion();
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el || reduce) return;
    ensureGsap();
    const tween = gsap.fromTo(
      el,
      { opacity: 0, y: 12 },
      {
        opacity: 1,
        y: 0,
        duration: 0.4,
        ease: "power2.out",
        clearProps: "opacity,transform",
      },
    );
    return () => {
      tween.kill();
    };
  }, [viewKey, reduce]);
  return ref;
}

/**
 * Ticker-driven count-up that always lands exactly on target and re-runs
 * only when the target changes. Reduced motion jumps straight to target.
 */
export function useGsapCountUp(target: number, duration = 0.9, decimals = 0): number {
  const reduce = useGsapReducedMotion();
  const [value, setValue] = useState(() => (reduce ? target : 0));
  useLayoutEffect(() => {
    if (reduce) {
      setValue(target);
      return;
    }
    ensureGsap();
    const state = { v: 0 };
    const factor = 10 ** decimals;
    const tween = gsap.to(state, {
      v: target,
      duration,
      ease: "power2.out",
      onUpdate: () => setValue(Math.round(state.v * factor) / factor),
      onComplete: () => setValue(target),
    });
    return () => {
      tween.kill();
    };
  }, [target, duration, decimals, reduce]);
  return value;
}

/** Locale-formatted animated number. Final frame is always exact. */
export function GsapCount({
  value,
  decimals = 0,
  duration = 0.9,
  format,
  className,
  dir,
}: {
  value: number;
  decimals?: number;
  duration?: number;
  format?: (n: number) => string;
  className?: string;
  dir?: "ltr" | "rtl" | "auto";
}) {
  const current = useGsapCountUp(value, duration, decimals);
  return (
    <span className={className} dir={dir}>
      {format ? format(current) : current}
    </span>
  );
}
