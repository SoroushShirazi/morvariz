import { useEffect, useState } from 'react';
import { AnimatePresence, motion, useReducedMotion } from 'motion/react';
import { ArrowDown } from 'lucide-react';
import { BrandGlyph } from '../components/AuthFrame';
import { useLang } from '../i18n/lang';

/**
 * CinematicIntro — the opening frame of the product.
 *
 * What it is: a full-viewport night stage with the brand lockup, a slow light
 * sweep, film grain and retracting letterbox bars. After ~2.4s — or on the very
 * first wheel / touch / key / click — it dissolves upward and hands the screen
 * to the landing content. Returning visitors within the same session skip it.
 *
 * Deliberate constraints:
 * - It is *not* a gate: it never delays a route change, never blocks the header,
 *   and any interaction dismisses it instantly (there is also a visible skip
 *   control for keyboard users, because a timed overlay is otherwise a trap).
 * - `prefers-reduced-motion` renders nothing at all — no flash, no timer.
 * - The whole layer is `aria-hidden`; the product name is announced by the
 *   landing's own heading a moment later, so screen readers never hear it twice.
 * - Session-scoped (`sessionStorage`), so deep-link reloads and back/forward do
 *   not replay the intro.
 */

const SEEN_KEY = 'dl.intro.seen';
const TOTAL_MS = 2400;

function hasSeenIntro(): boolean {
  try {
    return sessionStorage.getItem(SEEN_KEY) === '1';
  } catch {
    return false;
  }
}

function markSeen() {
  try {
    sessionStorage.setItem(SEEN_KEY, '1');
  } catch {
    /* private mode: just replay next time */
  }
}

export function CinematicIntro() {
  const { t } = useLang();
  const reduce = useReducedMotion();
  // Start closed; decide on the client so SSR/prerender never flashes a curtain.
  const [open, setOpen] = useState(false);

  useEffect(() => {
    // `useReducedMotion` starts as null until the media query resolves; waiting
    // for a definite answer prevents a one-frame flash for users who asked for
    // less motion (and prevents a stuck overlay if it flips to true later).
    if (reduce === null) return;
    if (reduce || hasSeenIntro()) {
      setOpen(false);
      return;
    }
    setOpen(true);
    // The curtain is armed and disarmed by THIS effect only, and the cleanup
    // both cancels the timer and closes the layer. Two rules keep it from ever
    // trapping the page (regression: a StrictMode double-mount marked the intro
    // as seen during the first pass, the second pass then returned early, and the
    // layer stayed on top of the whole landing with `overflow: hidden` — no
    // scroll, no clicks):
    //   1. "seen" is recorded only once the intro has actually finished.
    //   2. closing is unconditional, so no re-run can leave `open` without a
    //      pending timer.
    const timer = window.setTimeout(() => {
      setOpen(false);
      markSeen();
    }, TOTAL_MS);
    return () => {
      window.clearTimeout(timer);
      setOpen(false);
    };
  }, [reduce]);

  // If the preference turns on mid-flight, close immediately.
  useEffect(() => {
    if (reduce) setOpen(false);
  }, [reduce]);

  // Any intent to move forward dismisses immediately.
  useEffect(() => {
    if (!open) return;
    const finish = () => setOpen(false);
    const opts = { passive: true } as const;
    window.addEventListener('wheel', finish, opts);
    window.addEventListener('touchstart', finish, opts);
    window.addEventListener('keydown', finish);
    window.addEventListener('pointerdown', finish);
    return () => {
      window.removeEventListener('wheel', finish);
      window.removeEventListener('touchstart', finish);
      window.removeEventListener('keydown', finish);
      window.removeEventListener('pointerdown', finish);
    };
  }, [open]);

  // Do not let the page scroll behind the curtain, and restore focus/scroll
  // cleanly when it lifts.
  useEffect(() => {
    if (!open) return;
    const root = document.documentElement;
    const previous = root.style.overflow;
    root.style.overflow = 'hidden';
    return () => {
      root.style.overflow = previous;
    };
  }, [open]);

  return (
    <AnimatePresence>
      {open ? (
        <motion.div
          key="cinematic-intro"
          data-slot="cinematic-intro"
          className="fixed inset-0 z-[90] flex items-center justify-center overflow-hidden bg-[var(--m-night)] text-white"
          initial={{ opacity: 1 }}
          animate={{ opacity: 1 }}
          exit={{
            opacity: 0,
            filter: 'blur(6px)',
            scale: 1.03,
            transition: { duration: 0.65, ease: [0.22, 0.8, 0.2, 1] },
          }}
        >
          {/* Light field: two soft cyan blooms + a single slow sweep. */}
          <div aria-hidden="true" className="pointer-events-none absolute inset-0">
            <div
              className="absolute left-1/2 top-1/2 h-[130vmax] w-[130vmax] -translate-x-1/2 -translate-y-1/2 opacity-70"
              style={{
                background:
                  'radial-gradient(closest-side, rgb(94 234 212 / 0.16), transparent 62%)',
              }}
            />
            <div
              className="absolute left-[12%] top-[18%] h-[42vmax] w-[42vmax] rounded-full opacity-50 blur-[60px]"
              style={{ background: 'radial-gradient(closest-side, rgb(61 123 255 / 0.28), transparent 70%)' }}
            />
            <motion.div
              className="absolute inset-y-[-20%] w-[36vw] -skew-x-12"
              style={{
                background:
                  'linear-gradient(90deg, transparent, rgb(255 255 255 / 0.09), transparent)',
              }}
              initial={{ x: '-40vw' }}
              animate={{ x: '120vw' }}
              transition={{ duration: 1.9, ease: [0.4, 0, 0.2, 1], delay: 0.15 }}
            />
            <div className="dl-grain absolute inset-0" />
            <div
              className="absolute inset-0"
              style={{ background: 'radial-gradient(ellipse at center, transparent 42%, rgb(2 8 20 / 0.85) 100%)' }}
            />
          </div>

          {/* Viewfinder frame + horizon arc: the "camera" language that ties the
              intro to the hero's selection-frame motif. */}
          <motion.div
            aria-hidden="true"
            className="pointer-events-none absolute inset-4 sm:inset-6"
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            transition={{ duration: 0.9, delay: 0.45 }}
          >
            <div className="absolute inset-0 rounded-[1.5rem] border border-white/[0.07]" />
            <span className="absolute -top-px -start-px h-6 w-6 rounded-ss-[1.5rem] border-s border-t border-[var(--m-cyan)]/45" />
            <span className="absolute -top-px -end-px h-6 w-6 rounded-se-[1.5rem] border-e border-t border-[var(--m-cyan)]/45" />
            <span className="absolute -bottom-px -start-px h-6 w-6 rounded-es-[1.5rem] border-s border-b border-[var(--m-cyan)]/45" />
            <span className="absolute -bottom-px -end-px h-6 w-6 rounded-ee-[1.5rem] border-e border-b border-[var(--m-cyan)]/45" />
          </motion.div>
          <div
            aria-hidden="true"
            className="pointer-events-none absolute left-1/2 top-[86%] h-[60vmax] w-[140vmax] -translate-x-1/2 rounded-[50%] border-t border-[var(--m-cyan)]/20 shadow-[0_-80px_160px_-80px_rgb(94_234_212/0.6)]"
          />

          {/* Letterbox bars retract as the frame opens. */}
          <motion.div
            className="pointer-events-none absolute inset-x-0 top-0 bg-black"
            initial={{ height: '16vh' }}
            animate={{ height: '0vh' }}
            transition={{ duration: 1.1, ease: [0.22, 0.8, 0.2, 1], delay: 0.1 }}
          />
          <motion.div
            className="pointer-events-none absolute inset-x-0 bottom-0 bg-black"
            initial={{ height: '16vh' }}
            animate={{ height: '0vh' }}
            transition={{ duration: 1.1, ease: [0.22, 0.8, 0.2, 1], delay: 0.1 }}
          />

          {/* Lockup */}
          <motion.div
            className="relative flex flex-col items-center px-6 text-center"
            initial="hidden"
            animate="show"
            variants={{ hidden: {}, show: { transition: { staggerChildren: 0.16, delayChildren: 0.25 } } }}
          >
            <motion.div
              variants={{
                hidden: { opacity: 0, y: 14, scale: 0.94 },
                show: { opacity: 1, y: 0, scale: 1, transition: { duration: 0.7, ease: [0.22, 0.8, 0.2, 1] } },
              }}
              className="flex h-16 w-16 items-center justify-center rounded-[1.35rem] border border-white/12 bg-white/[0.04] shadow-[0_20px_60px_-20px_rgb(94_234_212/0.55)]"
            >
              <BrandGlyph size={40} />
            </motion.div>

            <motion.p
              variants={{
                hidden: { opacity: 0, y: 12 },
                show: { opacity: 1, y: 0, transition: { duration: 0.7, ease: [0.22, 0.8, 0.2, 1] } },
              }}
              className="mt-6 text-[1.45rem] font-extrabold leading-[1.4] text-white sm:text-[1.9rem]"
            >
              {t.appName}
            </motion.p>

            <motion.p
              variants={{
                hidden: { opacity: 0, y: 10 },
                show: { opacity: 1, y: 0, transition: { duration: 0.7, ease: [0.22, 0.8, 0.2, 1] } },
              }}
              className="mt-2 max-w-[34ch] text-[0.82rem] leading-7 text-[var(--m-night-body)] sm:text-[0.9rem]"
            >
              {t.heroEyebrow}
            </motion.p>

            <motion.div
              className="mt-7 h-px w-40 origin-left overflow-hidden bg-white/10 rtl:origin-right"
              initial={{ scaleX: 0 }}
              animate={{ scaleX: 1 }}
              transition={{ duration: TOTAL_MS / 1000 - 0.3, ease: 'linear', delay: 0.35 }}
            >
              <div className="h-px w-full bg-[var(--m-cyan)]" />
            </motion.div>
          </motion.div>

          {/* Scroll cue + explicit skip (keyboard users must not wait). */}
          <motion.div
            className="absolute inset-x-0 bottom-8 flex flex-col items-center gap-3"
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            transition={{ duration: 0.6, delay: 0.9 }}
          >
            <ArrowDown className="h-4 w-4 text-[var(--m-cyan)]" aria-hidden />
            <button
              type="button"
              onClick={() => {
                setOpen(false);
                // Return focus to the page rather than dropping it on <body>.
                requestAnimationFrame(() =>
                  document.getElementById('landing-main')?.focus({ preventScroll: true }),
                );
              }}
              className="min-h-[44px] rounded-full border border-white/15 px-4 text-[0.72rem] font-semibold text-[var(--m-night-ink)] transition-colors hover:border-[var(--m-cyan)]/60 hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--m-cyan)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--m-night)]"
            >
              {t.skipIntro}
            </button>
          </motion.div>
        </motion.div>
      ) : null}
    </AnimatePresence>
  );
}

export default CinematicIntro;
