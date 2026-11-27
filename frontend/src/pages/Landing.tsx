// Public landing page — reference-driven editorial layout (deep teal, porcelain, Manrope).
// Content is written for Morvariz and stays honest: the product preview is explicitly a
// Demo preview, integration limits are stated in prose (not status badges), and no customer
// counts, ROI numbers, certifications or vendor logos are claimed. All copy is
// dictionary-backed (fa/en/ar/de).

import { Suspense, lazy, useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { motion, useInView, useReducedMotion } from 'motion/react';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { BackArrow, FwdArrow, LanguageSelect } from '../components/ui';
import { Button } from '@/components/ui/button';
import { MolarEngraving, PlateCorners } from '../landing/EngravedPlate';
import { CapabilityCards } from '../landing/CapCards';
import { SeoHead } from '../landing/SeoHead';
import { CubeLoader } from '../components/ui/cube-loader';

const HeroTooth = lazy(() =>
  import('../landing/HeroTooth').then((module) => ({ default: module.HeroTooth })),
);

const StudioShowcase = lazy(() =>
  import('../landing/StudioShowcase').then((module) => ({ default: module.StudioShowcase })),
);

// Journey canvas is below the fold: lazy so three.js leaves the initial chunk
// (app pages like login/queue never download it).
const StepScene = lazy(() =>
  import('../landing/JourneyScenes').then((module) => ({ default: module.StepScene })),
);

/** Header anchors: the catalogue, the two work surfaces, AI and security. */
const HEADER_LINKS = ['capabilities', 'workflow', 'studio', 'ai', 'security'] as const;

/** Section-entry hairline: a gradient rule that fades at both ends, with a
 *  teal heart at the center. Symmetric, so RTL needs no mirroring. */
function Hairline({ dark = false }: { dark?: boolean }) {
  return (
    <div
      aria-hidden
      className={`pointer-events-none h-px w-full ${
        dark
          ? 'bg-[linear-gradient(90deg,transparent,rgb(148_197_255/0.22)_16%,color-mix(in_srgb,var(--m-cyan)_75%,transparent)_50%,rgb(148_197_255/0.22)_84%,transparent)]'
          : 'bg-[linear-gradient(90deg,transparent,var(--m-line)_16%,color-mix(in_srgb,var(--m-teal-mid)_85%,transparent)_50%,var(--m-line)_84%,transparent)]'
      }`}
    />
  );
}

/** Quiet section tag: a small rounded pill in teal tint, sentence case, no
 *  tracking — readable in fa/ar and en/de alike. One tag per section max. */
function Eyebrow({ children }: { children: React.ReactNode }) {
  return (
    <p>
      <span className="inline-flex items-center gap-1.5 rounded-full bg-[var(--m-teal-soft)] px-3.5 py-1.5 text-[0.76rem] font-bold text-[var(--m-teal-deep)]">
        <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-teal)]" />
        {children}
      </span>
    </p>
  );
}

/** Secondary CTA built on the shared Button primitive (outline pill) so the
 *  pair with the filled .m-btn primary reads as one clear hierarchy. The night
 *  tone is used on the midnight hero/footer, the light tone on porcelain. */
function MarketingSecondaryLink({
  to,
  tone = 'night',
  className = '',
  children,
}: {
  to: string;
  tone?: 'night' | 'light';
  className?: string;
  children: React.ReactNode;
}) {
  const palette =
    tone === 'night'
      ? 'border-[1.5px] border-white/80 bg-transparent text-[var(--m-night-ink)] hover:border-[var(--m-cyan)] hover:bg-white/10 hover:text-white focus-visible:ring-[var(--m-cyan)] focus-visible:ring-offset-[var(--m-night)]'
      : 'border-[1.5px] border-[var(--m-ink)] bg-transparent text-[var(--m-ink)] hover:border-[var(--m-teal-deep)] hover:bg-[var(--m-ink)] hover:text-white focus-visible:ring-[var(--m-teal)] focus-visible:ring-offset-[var(--m-teal-soft)]';
  return (
    <Button asChild variant="outline" size="lg" className={`rounded-full px-6 text-[0.95rem] font-bold ${palette} ${className}`}>
      <Link to={to}>{children}</Link>
    </Button>
  );
}

/** Headings reveal once with a soft rise; real h2, static under reduced motion. */
function WipeHeading({ children, className }: { children: React.ReactNode; className?: string }) {
  const reduceMotion = useReducedMotion();
  const ref = useRef<HTMLHeadingElement | null>(null);
  const inView = useInView(ref, { once: true, margin: '-12% 0px -12% 0px' });
  return (
    <motion.h2
      ref={ref}
      className={className}
      initial={reduceMotion ? undefined : { opacity: 0, y: 22 }}
      animate={inView ? { opacity: 1, y: 0 } : undefined}
      transition={reduceMotion ? { duration: 0 } : { duration: 0.6, ease: [0.22, 1, 0.36, 1] }}
    >
      {children}
    </motion.h2>
  );
}

/** The four concerns as a calm editorial list: one column, hairline
 *  separators, a monospace ordinal and generous leading. Deliberately static —
 *  the page already carries enough motion, and this section has to be readable
 *  at a glance. */
function ProblemList({ items }: { items: { title: string; body: string }[] }) {
  return (
    <ol className="mt-12 border-t border-[var(--m-line)]">
      {items.map((item, index) => (
        <li
          key={item.title}
          // Hook for the problem-card chrome in index.css (hover lift) and for
          // the marketing structure tests; it had been dropped in the rebuild,
          // leaving the CSS rule dead.
          data-testid="problem-card"
          className="grid gap-3 border-b border-[var(--m-line)] py-8 transition-colors motion-safe:duration-300 hover:bg-[var(--m-cream)] sm:grid-cols-[4.5rem_1fr] sm:gap-8 sm:py-10"
        >
          <span
            aria-hidden
            className="tnum text-[0.8rem] font-bold tracking-[0.16em] text-[var(--m-teal-deep)]"
          >
            {String(index + 1).padStart(2, '0')}
          </span>
          <div className="min-w-0">
            <h3 className="text-[1.05rem] font-bold leading-8 text-[var(--m-ink)] sm:text-[1.15rem]">
              {item.title}
            </h3>
            <p className="mt-2 max-w-[68ch] text-[0.95rem] leading-8 text-[var(--m-body)]">
              {item.body}
            </p>
          </div>
        </li>
      ))}
    </ol>
  );
}

/** The headline carries the hero without a drawn frame or decorative border. */

/** Staged hero placeholder: the same midnight panel chrome the live canvas
 *  sits in, with the tooth outline breathing under a small cube. The 3D chunk
 *  (~700KB) can take seconds on a first visit — a bare cube on the open stage
 *  reads as broken, while this reads as the specimen materializing. Same
 *  footprint as the canvas (the parent sets min-h), so there is no layout
 *  shift when the scene mounts. */
function HeroStageFallback({ label, loading }: { label: string; loading: string }) {
  return (
    <div
      data-testid="hero-stage-fallback"
      role="status"
      aria-label={loading}
      className="absolute inset-0 flex flex-col items-center justify-center gap-4 rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-[rgb(6_18_34/0.6)]"
    >
      <svg
        aria-hidden
        viewBox="0 0 120 160"
        className="h-28 w-20 text-[var(--m-cyan)] opacity-80"
      >
        <path
          d="M38 22c0-8 8-13 17-11 5 1 7 5 9 5h5c2 0 4-4 9-5 9-2 17 3 17 11 0 18-7 25-10 43-2 12-4 26-10 26-7 0-5-19-10-19s-2 19-10 19c-6 0-8-14-10-26-3-18-7-25-7-43Z"
          fill="none"
          stroke="currentColor"
          strokeWidth="3"
          strokeLinejoin="round"
        />
        <circle cx="74" cy="60" r="3" fill="currentColor" />
        <circle cx="88" cy="82" r="3" fill="currentColor" />
        <line x1="74" y1="60" x2="88" y2="82" stroke="currentColor" strokeWidth="1.5" strokeDasharray="4 3" />
      </svg>
      <CubeLoader size="md" decorative className="[--cube-color:var(--m-cyan)]" />
      <p className="max-w-[26ch] text-center text-xs font-semibold leading-5 text-[var(--m-night-body)]">
        {label}
      </p>
      <span className="sr-only">{loading}</span>
    </div>
  );
}

/** Hero stage with a two-frame deferral: the 3D chunk and its WebGL scene cost
 *  ~1 s of main-thread work, so it must not compete with the first paint of the
 *  headline. The fallback occupies the identical box, so deferring costs no
 *  layout shift and no visual gap — the specimen simply materializes a beat
 *  later. Reduced motion is unaffected (the fallback is static and the scene
 *  renders its resting pose). */
function HeroStage({ label, loading }: { label: string; loading: string }) {
  const [ready, setReady] = useState(false);
  useEffect(() => {
    let second = 0;
    const first = requestAnimationFrame(() => {
      second = requestAnimationFrame(() => setReady(true));
    });
    return () => {
      cancelAnimationFrame(first);
      cancelAnimationFrame(second);
    };
  }, []);
  if (!ready) return <HeroStageFallback label={label} loading={loading} />;
  return (
    <Suspense fallback={<HeroStageFallback label={label} loading={loading} />}>
      <HeroTooth label={label} progress={undefined} />
    </Suspense>
  );
}

/** Journey stage: one shared renderer, reframed per step. The expanded dialog
 *  and reduced-motion paths both render a static frame — no scroll-linked
 *  progress, no per-tick state. The scene still animates on its own loop;
 *  scrolling never drives it. */
function StepSceneLive({
  step,
  fill = false,
}: {
  step: number;
  targetRef?: React.RefObject<HTMLDivElement | null>;
  fill?: boolean;
  staticFrame?: boolean;
}) {
  return <StepScene step={step} fill={fill} scrollProgress={undefined} />;
}

function Wordmark({ dark = false }: { dark?: boolean }) {
  const gradientId = useId();
  return (
    <span className="flex items-center gap-2.5">
      <svg aria-hidden viewBox="0 0 32 32" className="h-8 w-8 shrink-0">
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stopColor="#5eead4" />
            <stop offset="1" stopColor="#0ea5a4" />
          </linearGradient>
        </defs>
        <rect x="1" y="1" width="30" height="30" rx="9" fill={`url(#${gradientId})`} />
        <path
          d="M9.5 8.5C9.5 7 10.7 6 12.1 6.2C13.4 6.4 14 7.3 15 7.3H17C18 7.3 18.6 6.4 19.9 6.2C21.3 6 22.5 7 22.5 8.5C22.5 10.8 21.8 11.9 21.5 14C21.2 16.2 20.9 20.5 19.3 20.5C18 20.5 18.2 17.2 16 17.2C13.8 17.2 14 20.5 12.7 20.5C11.1 20.5 10.8 16.2 10.5 14C10.2 11.9 9.5 10.8 9.5 8.5Z"
          fill="none"
          stroke="#06263b"
          strokeWidth="1.9"
          strokeLinejoin="round"
        />
        <path
          d="M11.6 9.8C11.6 9 12.1 8.5 12.9 8.4"
          fill="none"
          stroke="#06263b"
          strokeWidth="1.2"
          strokeLinecap="round"
          opacity="0.5"
        />
        <circle cx="22.6" cy="22.6" r="3" fill="#06263b" />
        <circle cx="21.7" cy="21.7" r="1" fill="#5eead4" />
      </svg>
      <span
        className={`whitespace-nowrap text-[1.05rem] font-extrabold leading-none tracking-[-0.02em] ${dark ? 'text-white' : ''}`}
      >
        Morvariz
      </span>
    </span>
  );
}

function Faq({ q, a }: { q: string; a: string }) {
  const id = useId();
  const [open, setOpen] = useState(false);
  return (
    // No overflow-hidden here: it would clip the keyboard focus ring that the
    // shared marketing focus style draws 3px outside the toggle.
    <div
      className={`rounded-2xl border bg-white transition-[border-color,box-shadow] motion-safe:duration-300 ${
        open
          ? 'border-[var(--m-teal-mid)] shadow-[0_1px_2px_rgb(10_10_10/0.04),0_22px_48px_-28px_rgb(0_116_119/0.45)]'
          : 'border-[var(--m-line)] shadow-[0_1px_2px_rgb(10_10_10/0.03)] hover:border-[var(--m-teal-mid)] hover:shadow-[0_16px_34px_-26px_rgb(8_38_59/0.4)]'
      }`}
    >
      <h3>
        <button
          type="button"
          id={`${id}-button`}
          aria-expanded={open}
          aria-controls={id}
          onClick={() => setOpen((v) => !v)}
          className="group flex min-h-[60px] w-full items-center justify-between gap-4 rounded-2xl px-5 py-4 text-start text-[0.98rem] font-bold transition-colors motion-safe:duration-200 hover:text-[var(--m-teal-deep)]"
        >
          <span>{q}</span>
          <span
            aria-hidden
            className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full border transition-[background-color,border-color,color,rotate,box-shadow] motion-safe:duration-300 ${
              open
                ? 'rotate-180 border-transparent bg-[var(--m-teal)] text-white shadow-[inset_0_1px_0_rgb(255_255_255/0.25)]'
                : 'border-[var(--m-line)] bg-[var(--m-cream)] text-[var(--m-teal-deep)] group-hover:border-[var(--m-teal-mid)] group-hover:bg-[var(--m-teal-soft)]'
            }`}
          >
            <svg viewBox="0 0 20 20" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth={2.1}>
              <path d="M5 8l5 5 5-5" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </span>
        </button>
      </h3>
      <div
        id={id}
        role="region"
        aria-labelledby={`${id}-button`}
        aria-hidden={!open}
        className={`grid transition-[grid-template-rows,visibility] motion-safe:duration-300 motion-safe:ease-out ${
          // Opening: visibility flips instantly so the reveal is pure height.
          // Closing: delay the visibility flip until the collapse finishes —
          // without the delay, visibility changes mid-transition and the
          // answer visibly "jumps" out before the row finishes closing.
          open ? '' : 'motion-safe:[transition-delay:0s,0.3s]'
        }`}
        style={{ gridTemplateRows: open ? '1fr' : '0fr', visibility: open ? 'visible' : 'hidden' }}
      >
        <div className="overflow-hidden rounded-b-2xl">
          <p className="border-t border-[var(--m-line)] bg-[var(--m-cream)]/40 px-5 py-4 text-[0.94rem] leading-7 text-[var(--m-body)]">{a}</p>
        </div>
      </div>
    </div>
  );
}

/** Honest status chip: a soft tinted surface, a hairline ring and a state dot.
 *  Sentence case and no letter-spacing, so Persian/Arabic joins stay intact.
 *  Same three honest states as everywhere else — no new vocabulary. */
function StatusChip({ state, className = '' }: { state: 'live' | 'partial' | 'planned'; className?: string }) {
  const { t } = useLang();
  const label = state === 'live' ? t.liveBadge : state === 'partial' ? t.partialBadge : t.plannedBadge;
  const tone =
    state === 'live'
      ? 'border-[rgb(0_116_119/0.22)] bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)]'
      : state === 'partial'
        ? 'border-[rgb(176_122_30/0.28)] bg-[#fbf3e2] text-[#7a5410]'
        : 'border-[var(--m-line)] bg-[var(--m-cream)] text-[var(--m-body)]';
  const dot =
    state === 'live' ? 'bg-[var(--m-teal)]' : state === 'partial' ? 'bg-[#b07a1e]' : 'bg-[var(--ink-3)]';
  return (
    <span
      className={`inline-flex shrink-0 items-center gap-1.5 rounded-full border px-2.5 py-1 text-[0.72rem] font-bold leading-none ${tone} ${className}`}
    >
      <span aria-hidden className={`inline-block h-1.5 w-1.5 rounded-full ${dot}`} />
      {label}
    </span>
  );
}

/** Interactive order journey: 8 steps, each with input/output/owner and an honest status.
 *  The step list is a pill rail: one measured indicator springs between rows
 *  (motion-safe) while the buttons stay the real controls. It is a vertical
 *  tablist with a roving tabindex — Home/End and all four arrows move
 *  selection, with Left/Right mirroring under RTL. The detail card keeps the
 *  live 3D scene mounted across step changes (it swaps scenes internally,
 *  never remounts WebGL), so only the copy animates between states. */
function Journey() {
  const { t, dir } = useLang();
  const reduceMotion = useReducedMotion();
  const [active, setActive] = useState(2);
  const [expanded, setExpanded] = useState(false);
  const expandBtnRef = useRef<HTMLButtonElement>(null);
  const closeBtnRef = useRef<HTMLButtonElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const railRef = useRef<HTMLOListElement>(null);
  const stepRefs = useRef<Array<HTMLButtonElement | null>>([]);
  const [pill, setPill] = useState({ x: 0, y: 0, width: 0, height: 0 });
  const wasExpanded = useRef(false);
  const steps: { title: string; body: string; state: 'live' | 'partial' | 'planned' }[] = [
    { title: t.j1Title, body: t.j1Body, state: 'live' },
    { title: t.j2Title, body: t.j2Body, state: 'live' },
    { title: t.j3Title, body: t.j3Body, state: 'live' },
    { title: t.j4Title, body: t.j4Body, state: 'live' },
    { title: t.j5Title, body: t.j5Body, state: 'live' },
    { title: t.j6Title, body: t.j6Body, state: 'live' },
    { title: t.j7Title, body: t.j7Body, state: 'live' },
    { title: t.j8Title, body: t.j8Body, state: 'partial' },
  ];

  // Sliding indicator: measured from the real buttons with rects (the <li>
  // rows are position:relative for their z-index, so offsetTop would resolve
  // against the row and always return 0). Rect math against the rail is
  // correct regardless of which ancestor is positioned, and ResizeObserver
  // keeps it honest across font loads and locale width changes.
  useLayoutEffect(() => {
    const rail = railRef.current;
    if (!rail) return;
    const measure = () => {
      const button = stepRefs.current[active];
      const railRect = rail.getBoundingClientRect();
      if (!button) return;
      const rect = button.getBoundingClientRect();
      setPill({
        x: rect.left - railRect.left - rail.clientLeft + rail.scrollLeft,
        y: rect.top - railRect.top - rail.clientTop + rail.scrollTop,
        width: rect.width,
        height: rect.height,
      });
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(rail);
    stepRefs.current.forEach((button) => {
      if (button) observer.observe(button);
    });
    window.addEventListener('resize', measure);
    return () => {
      observer.disconnect();
      window.removeEventListener('resize', measure);
    };
  }, [active, steps.length]);

  const select = (index: number, revealPanel = false) => {
    setActive(index);
    // On stacked (mobile/tablet) layouts the detail panel sits below the step
    // list, so bring it into view; desktop keeps the sticky rail. 'start' +
    // scroll-mt-24 lands the panel title just below the sticky header.
    if (revealPanel && window.matchMedia('(max-width: 1023px)').matches) {
      panelRef.current?.scrollIntoView({
        behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth',
        block: 'start',
      });
    }
  };

  // Roving tabindex + both arrow axes. Left/Right follow reading direction, so
  // RTL reverses them rather than pointing against the visual flow.
  const onRailKeyDown = (event: React.KeyboardEvent<HTMLOListElement>) => {
    const last = steps.length - 1;
    let next: number;
    if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = last;
    else if (event.key === 'ArrowDown') next = Math.min(last, active + 1);
    else if (event.key === 'ArrowUp') next = Math.max(0, active - 1);
    else if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
      const forward = event.key === 'ArrowRight' ? 1 : -1;
      next = Math.max(0, Math.min(last, active + (dir === 'rtl' ? -forward : forward)));
    } else return;
    event.preventDefault();
    if (next !== active) setActive(next);
    stepRefs.current[next]?.focus();
  };

  // Expanded viewer: same live renderer reframed (no remount, no second WebGL
  // context). Escape closes, focus returns to the trigger, body scroll locks.
  useEffect(() => {
    if (!expanded) {
      if (wasExpanded.current) {
        wasExpanded.current = false;
        expandBtnRef.current?.focus();
      }
      return;
    }
    wasExpanded.current = true;
    closeBtnRef.current?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setExpanded(false);
    };
    document.addEventListener('keydown', onKey);
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = prevOverflow;
    };
  }, [expanded]);
  // Keyboard containment for the expanded dialog: Tab cycles inside.
  const onDialogKeyDown = (e: React.KeyboardEvent) => {
    if (e.key !== 'Tab') return;
    const dialog = e.currentTarget as HTMLElement;
    const focusables = Array.from(
      dialog.querySelectorAll<HTMLElement>('button, a[href], [tabindex]:not([tabindex="-1"])'),
    );
    if (focusables.length === 0) return;
    const first = focusables[0];
    const last = focusables[focusables.length - 1];
    if (e.shiftKey && document.activeElement === first) {
      e.preventDefault();
      last.focus();
    } else if (!e.shiftKey && document.activeElement === last) {
      e.preventDefault();
      first.focus();
    }
  };

  return (
    <div className="mt-12 grid grid-cols-[minmax(0,1fr)] gap-6 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)]">
      <ol
        ref={railRef}
        role="tablist"
        aria-orientation="vertical"
        aria-label={t.journeyTitle}
        onKeyDown={onRailKeyDown}
        className="relative flex min-w-0 flex-col gap-1 rounded-[1.4rem] border border-[var(--m-line)] bg-[var(--m-cream)]/70 p-1.5 lg:sticky lg:top-24 lg:max-h-[calc(100dvh-7rem)] lg:self-start lg:overflow-y-auto lg:overscroll-contain"
      >
        {pill.width > 0 ? (
          <motion.span
            aria-hidden
            initial={false}
            animate={{ x: pill.x, y: pill.y, width: pill.width, height: pill.height }}
            transition={
              reduceMotion
                ? { duration: 0 }
                : { type: 'spring', stiffness: 460, damping: 42, mass: 0.7 }
            }
            className="pointer-events-none absolute left-0 top-0 rounded-full border border-[var(--m-teal-mid)] bg-white shadow-[0_1px_2px_rgb(10_10_10/0.05),0_12px_28px_-16px_rgb(0_116_119/0.55)]"
          />
        ) : null}
        {steps.map((step, index) => {
          const isActive = index === active;
          return (
            <li key={step.title} role="presentation" className="relative z-10">
              <button
                ref={(el) => {
                  stepRefs.current[index] = el;
                }}
                type="button"
                role="tab"
                id={`journey-step-${index}`}
                aria-selected={isActive}
                aria-current={isActive ? 'step' : undefined}
                aria-controls="journey-detail"
                tabIndex={isActive ? 0 : -1}
                onClick={() => select(index, true)}
                className={`flex min-h-[56px] w-full items-center gap-3 rounded-full border border-transparent px-2.5 py-2 text-start transition-[background-color,color] motion-safe:duration-[var(--dur-std)] ease-[var(--ease-out)] ${
                  isActive
                    ? 'text-[var(--m-teal-deep)]'
                    : 'text-[var(--m-ink)] hover:bg-white/60'
                }`}
              >
                <span
                  aria-hidden
                  className={`flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-[0.7rem] font-extrabold transition-colors motion-safe:duration-200 ${
                    isActive
                      ? 'bg-[var(--m-teal)] text-white'
                      : 'border border-[var(--m-line)] bg-white text-[var(--m-teal-deep)]'
                  }`}
                >
                  {index + 1}
                </span>
                <span
                  title={step.title}
                  className="block min-w-0 flex-1 whitespace-normal break-words text-[0.88rem] font-bold leading-5"
                >
                  {step.title}
                </span>
                {/* The chip repeats what the detail panel already shows; below
                    sm it steals ~72px from the only label, so it is hidden
                    there and every title gets the full row. */}
                <StatusChip state={step.state} className="hidden sm:inline-flex" />
              </button>
            </li>
          );
        })}
      </ol>
      <div
        ref={panelRef}
        id="journey-detail"
        role="tabpanel"
        aria-labelledby={`journey-step-${active}`}
        className="relative flex min-h-[240px] scroll-mt-24 flex-col justify-center rounded-[var(--r-lg)] border border-[var(--m-line)] bg-white p-5 shadow-[0_1px_2px_rgb(10_10_10/0.04),0_30px_70px_-44px_rgb(8_59_61/0.4)] sm:p-7"
      >
        <span
          aria-hidden
          className="pointer-events-none absolute inset-x-8 top-0 h-px bg-[linear-gradient(90deg,transparent,var(--m-teal-mid),transparent)]"
        />
        {/* Live region stays mounted; only the keyed copy inside animates, so
            step changes are still announced and no scene/WebGL remounts. */}
        <div aria-live="polite">
          <motion.div
            key={active}
            initial={reduceMotion ? false : { opacity: 0, y: 8 }}
            animate={{ opacity: 1, y: 0 }}
            transition={
              reduceMotion ? { duration: 0 } : { duration: 0.34, ease: [0.22, 1, 0.36, 1] }
            }
          >
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="tnum text-[0.7rem] font-bold tracking-[0.16em] text-[var(--m-teal)]">
                {String(active + 1).padStart(2, '0')} / {String(steps.length).padStart(2, '0')}
              </span>
              <StatusChip state={steps[active].state} />
            </div>
            <h3 className="m-display mt-2 text-[1.4rem] font-extrabold sm:text-[1.7rem]">{steps[active].title}</h3>
            <p className="mt-3 max-w-prose text-[0.98rem] leading-8 text-[var(--m-body)]">{steps[active].body}</p>
          </motion.div>
        </div>
        <Suspense
          fallback={
            <div
              role="status"
              aria-label={t.loading}
              className="mt-5 h-64 w-full animate-pulse rounded-[var(--r-lg)] border border-[var(--m-line)] bg-white/50 motion-reduce:animate-none sm:h-[340px]"
            >
              <span className="sr-only">{t.loading}</span>
            </div>
          }
        >
          {/* Backdrop is always mounted so its blur/opacity are a class toggle
              (mounting it per open would pop, and it must never blur the page
              while collapsed). visibility keeps it out of hit-testing. */}
          <div
            aria-hidden
            className={`fixed inset-0 z-[45] bg-[rgb(4_12_24/0.55)] transition-[opacity,visibility] motion-safe:duration-300 motion-reduce:transition-none ${
              expanded
                ? 'visible opacity-100'
                : 'invisible opacity-0 motion-safe:[transition-delay:0s,0.3s]'
            }`}
          />
          <div
            className={
              expanded
                ? 'fixed inset-0 z-50 overflow-auto overscroll-contain p-4 sm:p-5'
                : 'relative mt-5 min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--m-night-line)] bg-[var(--m-night)] p-2 shadow-[0_18px_44px_-28px_rgb(4_18_32/0.65)]'
            }
            role={expanded ? 'dialog' : undefined}
            aria-modal={expanded ? true : undefined}
            aria-label={expanded ? steps[active].title : undefined}
            id="journey-stage"
            aria-keyshortcuts={expanded ? 'Escape' : undefined}
            tabIndex={expanded ? -1 : undefined}
            onKeyDown={expanded ? onDialogKeyDown : undefined}
            onPointerDown={
              expanded
                ? (e) => {
                    // A click on the dimmed surround dismisses the lightbox;
                    // clicks inside the card bubble through to their controls.
                    if (e.target === e.currentTarget) setExpanded(false);
                  }
                : undefined
            }
          >
            <div
              className={
                expanded
                  ? 'relative mx-auto flex h-[calc(100dvh-2rem)] w-full max-w-5xl flex-col overflow-hidden rounded-[var(--r-lg)] border border-[var(--m-night-line)] bg-[var(--m-night)] p-3 shadow-[0_40px_120px_-40px_rgb(0_0_0/0.9)] sm:h-[calc(100dvh-2.5rem)] sm:p-4'
                  : undefined
              }
            >
              {expanded ? (
                <motion.div
                  initial={reduceMotion ? false : { opacity: 0, y: -6 }}
                  animate={{ opacity: 1, y: 0 }}
                  transition={
                    reduceMotion ? { duration: 0 } : { duration: 0.28, ease: [0.22, 1, 0.36, 1] }
                  }
                  className="mb-3 flex shrink-0 items-center gap-2 border-b border-[var(--m-night-line)] pb-3"
                >
                  <p className="tnum min-w-0 flex-1 truncate text-sm font-bold text-white">{steps[active].title}</p>
                  <StatusChip state={steps[active].state} />
                  <button
                    ref={closeBtnRef}
                    type="button"
                    onClick={() => setExpanded(false)}
                    aria-label={t.collapseView}
                    className="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--m-night-line)] bg-white/5 text-white transition-[background-color,border-color,color] hover:border-[var(--m-cyan)] hover:text-[var(--m-cyan)]"
                  >
                    <svg aria-hidden viewBox="0 0 16 16" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round">
                      <path d="M4 4l8 8M12 4l-8 8" />
                    </svg>
                  </button>
                </motion.div>
              ) : null}
              <div className={expanded ? 'min-h-0 flex-1' : undefined}>
                <StepSceneLive step={active} targetRef={panelRef} fill={expanded} staticFrame={expanded} />
              </div>
              {!expanded ? (
                <div className="mt-2 flex justify-stretch sm:justify-end">
                  <button
                    ref={expandBtnRef}
                    type="button"
                    onClick={() => setExpanded(true)}
                    aria-expanded={expanded}
                    aria-haspopup="dialog"
                    aria-controls="journey-stage"
                    className="inline-flex min-h-[44px] w-full items-center justify-center gap-2 rounded-full border border-[var(--m-night-line)] px-4 text-xs font-bold text-white transition-colors hover:border-[var(--m-cyan)] hover:text-[var(--m-cyan)] sm:w-auto"
                  >
                    <svg aria-hidden viewBox="0 0 16 16" className="h-3.5 w-3.5" fill="none" stroke="currentColor" strokeWidth={1.7}>
                      <path d="M6.5 2.5h-4v4M9.5 2.5h4v4M6.5 13.5h-4v-4M9.5 13.5h4v-4" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                    {t.expandView}
                  </button>
                </div>
              ) : null}
            </div>
          </div>
        </Suspense>
        <p className="mt-2 text-xs st-faint">{t.journeyCanvasNote}</p>
        <div className="mt-5 flex items-center gap-2">
          <button
            type="button"
            disabled={active === 0}
            onClick={() => setActive((i) => Math.max(0, i - 1))}
            aria-label={t.prevPage}
            title={t.prevPage}
            className="inline-flex min-h-[44px] items-center rounded-full border border-[var(--m-line)] px-5 text-sm font-semibold text-[var(--m-teal-deep)] transition-colors hover:border-[var(--m-teal)] hover:bg-[var(--m-teal-soft)] disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:border-[var(--m-line)] disabled:hover:bg-transparent"
          >
            <BackArrow />
          </button>
          {/* Visible position sits between the arrows; the polite live region
              above already announces the step change, so this stays hidden. */}
          <span aria-hidden className="tnum min-w-[3.5rem] text-center text-sm font-bold text-[var(--m-body)]">
            {active + 1} / {steps.length}
          </span>
          <button
            type="button"
            disabled={active === steps.length - 1}
            onClick={() => setActive((i) => Math.min(steps.length - 1, i + 1))}
            aria-label={t.nextPage}
            title={t.nextPage}
            className="inline-flex min-h-[44px] items-center rounded-full border border-[var(--m-line)] px-5 text-sm font-semibold text-[var(--m-teal-deep)] transition-colors hover:border-[var(--m-teal)] hover:bg-[var(--m-teal-soft)] disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:border-[var(--m-line)] disabled:hover:bg-transparent"
          >
            <FwdArrow />
          </button>
        </div>
      </div>
    </div>
  );
}

/** Interactive product tour: 6 tabs with distinct illustrative previews, all linking to sign-in. */
function Tour() {
  const { t, dir } = useLang();
  const [active, setActive] = useState(0);
  const reduceMotion = useReducedMotion();
  const tabs: { title: string; body: string; anchor: string }[] = [
    { title: t.tour1Title, body: t.tour1Body, anchor: '#workflow' },
    { title: t.tour2Title, body: t.tour2Body, anchor: '#studio' },
    { title: t.tour3Title, body: t.tour3Body, anchor: '#workflow' },
    { title: t.tour4Title, body: t.tour4Body, anchor: '#studio' },
    { title: t.tour5Title, body: t.tour5Body, anchor: '#workflow' },
    { title: t.tour6Title, body: t.tour6Body, anchor: '#integrations' },
  ];
  const tabRefs = useRef<Array<HTMLButtonElement | null>>([]);
  const onKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Home' || e.key === 'End') {
      e.preventDefault();
      const next = e.key === 'Home' ? 0 : tabs.length - 1;
      setActive(next);
      tabRefs.current[next]?.focus();
      return;
    }
    if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft' && e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
    e.preventDefault();
    const step = e.key === 'ArrowRight' || e.key === 'ArrowDown' ? 1 : -1;
    const next = (active + (dir === 'rtl' ? -step : step) + tabs.length) % tabs.length;
    setActive(next);
    tabRefs.current[next]?.focus();
  };
  return (
    <div className="mt-12">
      {/* Segmented control: one shared track holds the pills and a single
          layout-animated indicator glides under the active label (RTL-safe:
          motion measures real boxes, no physical left/right math). The track
          scrolls on narrow viewports; p-1.5 leaves room for the 3px focus
          outline so the scroll container cannot clip it. */}
      <div className="flex justify-start">
        <div
          role="tablist"
          aria-label={t.tourTitle}
          aria-orientation="horizontal"
          onKeyDown={onKeyDown}
          className="flex gap-1 overflow-x-auto rounded-full border border-[var(--m-line)] bg-white p-1.5 shadow-[inset_0_1px_0_rgb(255_255_255/0.9),0_1px_2px_rgb(10_10_10/0.04)] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden md:flex-wrap md:overflow-visible"
        >
          {tabs.map((tab, index) => {
            const isActive = index === active;
            return (
              <button
                key={tab.title}
                type="button"
                role="tab"
                id={`tour-tab-${index}`}
                aria-controls="tour-panel"
                aria-selected={isActive}
                tabIndex={isActive ? 0 : -1}
                ref={(el) => {
                  tabRefs.current[index] = el;
                }}
                onClick={() => setActive(index)}
                className={`relative isolate shrink-0 min-h-[44px] rounded-full px-4 text-[0.85rem] font-bold transition-colors motion-safe:duration-200 ${
                  isActive
                    ? 'text-white'
                    : 'text-[var(--m-body)] hover:bg-[var(--m-teal-soft)]/60 hover:text-[var(--m-teal-deep)]'
                }`}
              >
                {isActive ? (
                  <motion.span
                    aria-hidden
                    layoutId="tour-tab-indicator"
                    className="absolute inset-0 -z-10 rounded-full bg-[linear-gradient(180deg,color-mix(in_srgb,var(--m-teal)_88%,white)_0%,var(--m-teal)_55%,var(--m-teal-deep)_100%)] shadow-[0_10px_24px_-12px_rgb(0_116_119/0.7),inset_0_1px_0_rgb(255_255_255/0.28)]"
                    transition={reduceMotion ? { duration: 0 } : { type: 'spring', stiffness: 420, damping: 38 }}
                  />
                ) : null}
                <span className="relative">{tab.title}</span>
              </button>
            );
          })}
        </div>
      </div>
      <div
        role="tabpanel"
        id="tour-panel"
        aria-labelledby={`tour-tab-${active}`}
        aria-live="polite"
        className="m-frame mt-5 overflow-hidden shadow-[0_1px_2px_rgb(10_10_10/0.04),0_28px_64px_-36px_rgb(8_59_61/0.3)]"
      >
        <motion.div
          key={active}
          initial={reduceMotion ? false : { opacity: 0, y: 10 }}
          animate={{ opacity: 1, y: 0 }}
          transition={reduceMotion ? { duration: 0 } : { duration: 0.34, ease: [0.22, 1, 0.36, 1] }}
        >
          <div className="grid md:grid-cols-2">
            <div className="border-b border-[var(--m-line)] p-5 sm:p-6 md:border-b-0 md:border-e">
              <p>
                <span className="inline-flex items-center gap-1.5 rounded-full bg-[var(--m-teal-soft)] px-3 py-1 text-[0.72rem] font-bold text-[var(--m-teal-deep)]">
                  <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-teal)]" />
                  {t.tourEyebrow}
                </span>
              </p>
          <h3 className="m-display mt-2 text-[1.5rem] font-extrabold">{tabs[active].title}</h3>
          <p className="mt-2 text-[0.95rem] leading-7 text-[var(--m-body)]">{tabs[active].body}</p>
          <div className="mt-4 flex flex-wrap gap-2">
            <Link
              to="/login"
              className="m-btn min-h-[44px] w-full sm:w-auto"
            >
              {t.tourOpen}
              <span aria-hidden className="m-btn-arrow">
                <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-3.5 w-3.5 rtl:-scale-x-100">
                  <path d="M3.5 8h9M9.5 4.5 13 8l-3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
            </Link>
            <a
              href={tabs[active].anchor}
              aria-label={`${t.readMore} — ${tabs[active].title}`}
              className="m-btn-ghost min-h-[44px] w-full sm:w-auto"
            >
              {t.readMore}
            </a>
          </div>
        </div>
        <div className="m-grid-bg bg-[#f6faf9] p-3 shadow-[inset_0_1px_0_rgb(255_255_255/0.9)] sm:p-4" aria-hidden>
          {active === 0 ? (
            <ul className="flex flex-col gap-2">
              {[
                { id: 'C-2026-0142', label: t.stDraft },
                { id: 'C-2026-0141', label: t.stAccepted },
                { id: 'C-2026-0140', label: t.taskCompleted },
              ].map((row, i) => (
                <li key={row.id} className="tnum flex items-center justify-between gap-2 rounded-lg border border-[var(--m-line)] bg-white px-3 py-2.5 text-xs font-semibold shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
                  <span className="min-w-0 truncate"><bdi dir="ltr">{row.id}</bdi> · {row.label}</span>
                  <span
                    aria-hidden
                    className={`h-1.5 w-1.5 shrink-0 rounded-full ${
                      i === 0 ? 'bg-[var(--m-teal)] shadow-[0_0_0_3px_rgb(0_116_119/0.12)]' : 'border border-[var(--m-body)]/35'
                    }`}
                  />
                </li>
              ))}
            </ul>
          ) : active === 1 ? (
            <div className="flex flex-wrap gap-1.5" dir="ltr">
              {['18', '17', '16', '15', '14', '13', '12', '11', '21', '22', '23', '24'].map((tooth) => (
                <span
                  key={tooth}
                  className={`tnum inline-flex min-w-[2.1rem] items-center justify-center rounded-lg border px-2 py-1.5 text-[0.68rem] font-bold ${
                    tooth === '21' || tooth === '22'
                      ? 'border-[rgb(0_116_119/0.4)] bg-[linear-gradient(180deg,color-mix(in_srgb,var(--m-teal)_82%,white),var(--m-teal-deep))] text-white shadow-[inset_0_1px_0_rgb(255_255_255/0.35),0_6px_14px_-8px_rgb(0_116_119/0.8)]'
                      : 'border-[var(--m-line)] bg-[var(--m-cream)]/70 text-[var(--m-body)]'
                  }`}
                >
                  {tooth}
                </span>
              ))}
            </div>
          ) : active === 2 ? (
            <div className="flex flex-col gap-2">
              <div className="flex gap-1.5">
                {[t.assignedToMe, t.overdue].map((chip) => (
                  <span key={chip} className="rounded-full bg-[var(--m-teal)] px-2.5 py-1 text-[0.62rem] font-bold text-white shadow-[inset_0_1px_0_rgb(255_255_255/0.25),0_4px_10px_-6px_rgb(0_116_119/0.8)]">
                    {chip}
                  </span>
                ))}
              </div>
              {[
                { id: 'C-2026-0142', label: t.dueToday },
                { id: 'C-2026-0139', label: t.overdue },
              ].map((row) => (
                <div key={row.id} className="tnum rounded-lg border border-[var(--m-line)] bg-white px-3 py-2.5 text-xs font-semibold shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
                  <bdi dir="ltr">{row.id}</bdi> · {row.label}
                </div>
              ))}
            </div>
          ) : active === 3 ? (
            <div className="flex h-[190px] items-center justify-center rounded-md border border-[var(--m-night-line)] bg-[radial-gradient(120%_100%_at_50%_0%,#14324f_0%,var(--m-night)_70%)]">
              <svg viewBox="0 0 200 200" className="h-32 w-32">
                <path
                  d="M62 58c0-13 13-22 28-18 9 2 12 8 15 8h13c3 0 6-6 15-8 15-4 28 5 28 18 0 30-12 42-16 72-3 20-6 44-17 44-12 0-9-32-16-32s-4 32-16 32c-11 0-14-24-17-44-4-30-17-42-17-72Z"
                  fill="rgb(94 234 212 / 0.08)"
                  stroke="#5eead4"
                  strokeWidth="2.2"
                />
                <circle cx="118" cy="92" r="3.5" fill="#5eead4" />
                <circle cx="146" cy="128" r="3.5" fill="#5eead4" />
                <line x1="118" y1="92" x2="146" y2="128" stroke="#5eead4" strokeWidth="1.3" strokeDasharray="4 3" />
              </svg>
            </div>
          ) : active === 4 ? (
            <ul className="flex flex-col gap-1.5 text-[0.72rem]">
              {[t.aiRuleMissingShade, t.aiRuleNoModel, t.aiRuleDuePassed].map((row, i) => (
                <li key={row} className="flex items-center gap-2 rounded-lg border border-[var(--m-line)] bg-white px-2.5 py-2 font-semibold shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
                  <span aria-hidden className={`flex h-4 w-4 shrink-0 items-center justify-center rounded-full text-[0.55rem] font-bold ${i === 0 ? 'bg-[var(--err)] text-white' : 'border border-[var(--m-line)] text-[var(--ink-3)]'}`}>
                    {i === 0 ? '!' : 'i'}
                  </span>
                  {row}
                </li>
              ))}
            </ul>
          ) : (
            <ul className="flex flex-col gap-1.5 text-[0.72rem]">
              {['arch.stl · 12.4 MB', 'scan-upper.obj · 8.1 MB'].map((row) => (
                <li key={row} dir="ltr" className="tnum flex items-center justify-between gap-2 rounded-lg border border-[var(--m-line)] bg-white px-2.5 py-2 font-semibold shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
                  {row}
                  <span className="text-[0.6rem] text-[var(--m-teal-deep)]">↓</span>
                </li>
              ))}
            </ul>
          )}
        </div>
          </div>
        </motion.div>
      </div>
    </div>
  );
}

/** Demo preview of the case workspace. Every label is translated; the frame is marked as demo. */
function CasePreview() {
  const { t } = useLang();
  const teeth = ['11', '12', '13', '21', '22', '23', '24'];
  const timeline = [
    { label: t.step1Title, done: true },
    { label: t.step2Title, done: true },
    { label: t.step3Title, done: false },
    { label: t.step4Title, done: false },
  ];
  return (
    <div className="relative">
      {/* Layered elevation: a soft teal light pool behind the plate plus a
          stacked shadow ladder (contact line → mid lift → long ambient) so the
          demo sits on the page instead of being outlined onto it. */}
      <div
        aria-hidden
        className="pointer-events-none absolute inset-x-8 -top-6 h-32 rounded-[3rem] bg-[radial-gradient(60%_100%_at_50%_0%,rgb(0_116_119/0.14),transparent_72%)] blur-2xl"
      />
      <div className="relative overflow-hidden rounded-[1.75rem] border border-[var(--m-line)] bg-white shadow-[inset_0_1px_0_rgb(255_255_255/0.9),0_1px_2px_rgb(10_10_10/0.05),0_2px_6px_rgb(10_10_10/0.04),0_24px_48px_-28px_rgb(8_38_59/0.28),0_48px_96px_-48px_rgb(8_38_59/0.4)]">
      {/* Midnight status bar: demo identity + live state, always explicit. */}
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/5 bg-[linear-gradient(110deg,var(--m-night)_0%,#0a1a30_55%,#0e2a44_100%)] px-4 py-3 sm:px-5">
        <span className="flex min-w-0 items-center gap-2.5 text-xs font-semibold">
          <span className="shrink-0 rounded-full bg-[linear-gradient(180deg,#7ff5e3,#5eead4)] px-2.5 py-1 text-[0.65rem] font-extrabold uppercase tracking-wider text-[#06263b] shadow-[inset_0_1px_0_rgb(255_255_255/0.55)]">
            {t.demoBadge}
          </span>
          <span className="tnum truncate text-[var(--m-night-body)]" title={t.demoCase}>{t.demoCase}</span>
        </span>
        <span className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--m-cyan)]/40 bg-[var(--m-cyan)]/10 px-2.5 py-1 text-[0.7rem] font-bold text-[var(--m-cyan)] shadow-[inset_0_1px_0_rgb(255_255_255/0.08)]">
          <span aria-hidden className="relative flex h-1.5 w-1.5">
            <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-[var(--m-cyan)] opacity-60 motion-reduce:animate-none" />
            <span className="relative inline-flex h-1.5 w-1.5 rounded-full bg-[var(--m-cyan)]" />
          </span>
          {t.demoInProduction}
        </span>
      </div>

      <div className="grid gap-0 md:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
        {/* Left: case facts + timeline */}
        <div className="border-b border-[var(--m-line)] p-5 sm:p-6 md:border-b-0 md:border-e">
          <div className="grid gap-2.5 sm:grid-cols-2">
            <div className="rounded-xl border border-[var(--m-line)] bg-white px-3 py-2.5 shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
              <span className="block text-[0.6rem] font-bold uppercase tracking-[0.12em] st-faint">{t.clinic}</span>
              <bdi dir="ltr" title="Northside Dental" className="mt-0.5 block truncate text-[0.85rem] font-bold">Northside Dental</bdi>
            </div>
            <div className="rounded-xl border border-[var(--m-line)] bg-white px-3 py-2.5 shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
              <span className="block text-[0.6rem] font-bold uppercase tracking-[0.12em] st-faint">{t.dueDate}</span>
              <span className="tnum mt-0.5 inline-flex items-center gap-1.5 text-[0.85rem] font-bold text-[#b03240]">
                <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[#b03240]" />
                {t.demoToday}
              </span>
            </div>
          </div>

          <p className="mt-5 text-[0.68rem] font-extrabold uppercase tracking-[0.12em] st-faint">{t.tooth}</p>
          <div className="mt-2 flex flex-wrap gap-1.5">
            {teeth.map((tooth) => {
              const selected = tooth === '21' || tooth === '22';
              return (
                <span
                  key={tooth}
                  className={`tnum relative inline-flex min-w-[2.5rem] items-center justify-center rounded-xl border px-2.5 py-2 text-center text-[0.72rem] font-extrabold transition-[border-color,box-shadow,color,background-color] motion-safe:duration-200 ${
                    selected
                      ? 'border-[rgb(0_116_119/0.45)] bg-[var(--m-teal-deep)] text-white shadow-[inset_0_1px_0_rgb(255_255_255/0.25)]'
                      : 'border-[var(--m-line)] bg-[var(--m-cream)]/70 text-[var(--m-body)]'
                  }`}
                >
                  {tooth}
                  {selected ? (
                    <span aria-hidden className="absolute inset-x-2.5 bottom-1 h-0.5 rounded-full bg-white/65" />
                  ) : null}
                </span>
              );
            })}
          </div>

          <div className="mt-4 grid grid-cols-2 gap-2.5 text-[0.8rem]">
            {[
              { label: t.material, value: 'Zirconia' },
              { label: t.shade, value: 'A2' },
            ].map((spec) => (
              <div
                key={spec.label}
                className="relative overflow-hidden rounded-xl border border-[var(--m-line)] bg-white px-3 py-2.5 shadow-[0_1px_2px_rgb(10_10_10/0.03)]"
              >
                <span aria-hidden className="absolute inset-y-2 start-0 w-0.5 rounded-e-full bg-[var(--m-teal-mid)]" />
                <span className="block text-[0.6rem] font-bold uppercase tracking-[0.12em] st-faint">{spec.label}</span>
                <p className="mt-0.5 font-bold" dir="ltr">{spec.value}</p>
              </div>
            ))}
          </div>

          <p className="mt-5 text-[0.68rem] font-extrabold uppercase tracking-[0.12em] st-faint">{t.files}</p>
          <div className="mt-2 flex items-center justify-between gap-2 rounded-xl border border-[var(--m-line)] bg-white px-3 py-2.5 text-[0.75rem] shadow-[0_1px_2px_rgb(10_10_10/0.03)] transition-[border-color,box-shadow] motion-safe:duration-200 hover:border-[var(--m-teal-mid)] hover:shadow-[0_10px_22px_-18px_rgb(8_38_59/0.5)]">
            <span className="flex min-w-0 items-center gap-2">
              <span aria-hidden className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)]">
                <svg viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.7} className="h-4 w-4 shrink-0">
                  <path d="M5 3.5h7l3 3v10H5zM12 3.5V7h3" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
              <span className="tnum truncate font-bold" dir="ltr" title="arch.stl">arch.stl</span>
            </span>
            <span className="tnum shrink-0 rounded-full border border-[var(--m-line)] bg-[var(--m-cream)] px-2 py-0.5 text-[0.68rem] font-semibold st-mute" dir="ltr">12.4 MB</span>
          </div>

          <p className="mt-5 text-[0.68rem] font-extrabold uppercase tracking-[0.12em] st-faint">{t.history}</p>
          <div className="relative mt-3">
            <span aria-hidden className="absolute inset-y-1 start-[9px] w-px bg-[linear-gradient(180deg,var(--m-teal-mid),var(--m-line)_70%)]" />
            <ol className="flex flex-col gap-3">
              {timeline.map((step, index) => (
                <li key={step.label} className="relative flex items-center gap-2.5 ps-6 text-xs">
                  <span
                    aria-hidden
                    className={`absolute start-0 top-1/2 flex h-5 w-5 -translate-y-1/2 items-center justify-center rounded-full text-[0.6rem] font-extrabold ring-4 ring-white ${
                      step.done
                        ? 'bg-gradient-to-b from-[var(--m-teal)] to-[var(--m-teal-deep)] text-white'
                        : index === 2
                          ? 'border-2 border-[var(--m-teal)] bg-white text-[var(--m-teal-deep)]'
                          : 'border border-[var(--m-line)] bg-white text-[var(--ink-3)]'
                    }`}
                  >
                    {index + 1}
                  </span>
                  <span className={step.done || index === 2 ? 'font-bold' : 'st-mute'}>{step.label}</span>
                  {index === 2 ? (
                    <span className="ms-auto shrink-0 rounded-full bg-[var(--m-teal)] px-2 py-0.5 text-[0.6rem] font-bold text-white shadow-[0_4px_10px_-6px_rgb(0_116_119/0.9)]">
                      {t.demoInProduction}
                    </span>
                  ) : null}
                </li>
              ))}
            </ol>
          </div>
        </div>

        {/* Right: studio frame (line-art, clearly a demo viewport) */}
        <div className="relative min-h-[340px] overflow-hidden bg-[radial-gradient(120%_100%_at_50%_0%,#12314f_0%,var(--m-night)_62%)] p-4 shadow-[inset_0_0_0_1px_rgb(148_197_255/0.08)] sm:p-5">
          <div aria-hidden className="m-night-grid absolute inset-0 opacity-60" />
          <span aria-hidden className="pointer-events-none absolute start-4 top-14 h-4 w-4 border-s border-t border-white/15" />
          <span aria-hidden className="pointer-events-none absolute end-4 top-14 h-4 w-4 border-e border-t border-white/15" />
          <span aria-hidden className="pointer-events-none absolute bottom-14 end-4 h-4 w-4 border-e border-b border-white/15" />
          <div aria-hidden className="relative flex flex-wrap items-center justify-between gap-x-2 gap-y-1.5">
            <span className="rounded-lg border border-white/15 bg-white/10 px-2.5 py-1 text-[0.65rem] font-bold text-white shadow-[inset_0_1px_0_rgb(255_255_255/0.12)]">
              {t.sc3Title}
            </span>
            <span className="flex shrink-0 gap-1.5">
              {[t.presetIso, t.presetFit, t.presetWire].map((label) => (
                <span key={label} className="rounded-md border border-white/12 bg-white/5 px-2 py-0.5 text-[0.6rem] font-semibold text-[var(--m-night-ink)]">
                  {label}
                </span>
              ))}
            </span>
          </div>
          <div className="relative flex h-[280px] items-center justify-center sm:h-[300px]">
            <div aria-hidden className="absolute h-44 w-44 rounded-full bg-[var(--m-cyan)]/15 blur-3xl" />
            <svg viewBox="0 0 200 200" className="relative h-44 w-44 drop-shadow-[0_0_18px_rgb(94_234_212/0.35)]" aria-hidden>
              <path
                d="M62 58c0-13 13-22 28-18 9 2 12 8 15 8h13c3 0 6-6 15-8 15-4 28 5 28 18 0 30-12 42-16 72-3 20-6 44-17 44-12 0-9-32-16-32s-4 32-16 32c-11 0-14-24-17-44-4-30-17-42-17-72Z"
                fill="rgb(94 234 212 / 0.08)"
                stroke="#5eead4"
                strokeWidth="2.2"
                strokeLinejoin="round"
              />
              <path d="M85 92c10-4 20-4 30 0" stroke="#5eead4" strokeOpacity="0.55" strokeWidth="2" fill="none" strokeLinecap="round" />
              <circle cx="120" cy="74" r="4" fill="#5eead4" />
              <circle cx="150" cy="118" r="4" fill="#5eead4" />
              <line x1="120" y1="74" x2="150" y2="118" stroke="#5eead4" strokeWidth="1.4" strokeDasharray="4 3" />
            </svg>
          </div>
          <div aria-hidden dir="ltr" className="absolute bottom-3 start-4 flex items-center gap-1.5 rounded-full border border-white/15 bg-black/60 px-2.5 py-1 text-[0.62rem] text-white">
            <span className="tnum font-bold text-[var(--m-cyan)]">6.42</span>
            <span>mm</span>
          </div>
          <div aria-hidden className="absolute bottom-3 end-4 hidden items-center gap-1.5 rounded-full border border-white/15 bg-black/60 px-2.5 py-1 text-[0.62rem] text-white sm:flex">
            <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-cyan)]" />
            {t.demoBadge}
          </div>
        </div>
      </div>
      </div>
    </div>
  );
}

type GallerySlide = { src: string; title: string; body: string };

/** Product gallery: real workspace captures in a minimal frame. Only the active
 *  image is mounted (the next one is prefetched) so the first visit never
 *  downloads the whole set. The transition is opacity-only. */
function ProductGallery({ slides }: { slides: GallerySlide[] }) {
  const { t, dir } = useLang();
  const reduceMotion = useReducedMotion();
  const [active, setActive] = useState(0);
  const tabRefs = useRef<Array<HTMLButtonElement | null>>([]);
  const count = slides.length;
  const slide = slides[active];
  const counter = t.galleryCounter
    .replace('{current}', String(active + 1))
    .replace('{total}', String(count));

  const go = (next: number) => {
    const index = (next + count) % count;
    setActive(index);
    tabRefs.current[index]?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  };

  const preload = (src: string) => {
    const image = new Image();
    image.src = src;
  };

  useEffect(() => {
    if (count < 2) return;
    preload(slides[(active + 1) % count].src);
  }, [active, count, slides]);

  const onKeyDown = (event: React.KeyboardEvent) => {
    const step =
      event.key === 'ArrowRight' || event.key === 'ArrowDown'
        ? 1
        : event.key === 'ArrowLeft' || event.key === 'ArrowUp'
          ? -1
          : 0;
    if (!step) return;
    event.preventDefault();
    const next = (active + (dir === 'rtl' ? -step : step) + count) % count;
    setActive(next);
    tabRefs.current[next]?.focus();
  };

  return (
    <div className="mt-10 grid gap-4 lg:grid-cols-[minmax(0,1fr)_17rem] lg:items-start">
      {/* `figure` does not allow role="tabpanel" (axe aria-allowed-role);
          a div carries the panel semantics and keeps the caption structure. */}
      <div
        role="tabpanel"
        id="product-gallery-panel"
        aria-labelledby={`product-gallery-tab-${active}`}
        className="min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--m-line)] bg-white shadow-[0_1px_2px_rgb(10_10_10/0.05),0_30px_70px_-46px_rgb(8_38_59/0.5)]"
      >
        <div className="relative aspect-[16/10] w-full overflow-hidden bg-[var(--m-night)]">
          {reduceMotion ? (
            <img
              key={active}
              src={slide.src}
              alt={`${slide.title} — ${slide.body}`}
              width={1440}
              height={900}
              decoding="async"
              className="h-full w-full object-cover object-top"
            />
          ) : (
            <motion.img
              key={active}
              src={slide.src}
              alt={`${slide.title} — ${slide.body}`}
              width={1440}
              height={900}
              decoding="async"
              initial={{ opacity: 0 }}
              animate={{ opacity: 1 }}
              transition={{ duration: 0.28, ease: 'easeOut' }}
              className="h-full w-full object-cover object-top"
            />
          )}
        </div>
        <div
          aria-live="polite"
          className="flex flex-wrap items-start justify-between gap-3 border-t border-[var(--m-line)] px-4 py-4 sm:px-5"
        >
          <div className="min-w-0">
            <p className="text-[0.7rem] font-bold text-[var(--m-teal)]">{counter}</p>
            <h3 className="mt-1 text-[1.05rem] font-bold">{slide.title}</h3>
            <p className="mt-1 max-w-[62ch] text-[0.86rem] leading-6 text-[var(--m-body)]">{slide.body}</p>
          </div>
          <div className="flex shrink-0 items-center gap-1.5">
            <button
              type="button"
              onClick={() => go(active - 1)}
              aria-label={t.galleryPrev}
              className="inline-flex h-11 w-11 items-center justify-center rounded-full border border-[var(--m-line)] bg-white text-[1rem] font-bold text-[var(--m-body)] transition-opacity duration-150 hover:opacity-70"
            >
              <BackArrow />
            </button>
            <button
              type="button"
              onClick={() => go(active + 1)}
              aria-label={t.galleryNext}
              className="inline-flex h-11 w-11 items-center justify-center rounded-full border border-[var(--m-line)] bg-white text-[1rem] font-bold text-[var(--m-body)] transition-opacity duration-150 hover:opacity-70"
            >
              <FwdArrow />
            </button>
          </div>
        </div>
      </div>

      <div
        role="tablist"
        aria-label={t.galleryEyebrow}
        onKeyDown={onKeyDown}
        className="m-snap-rail flex min-w-0 gap-2 overflow-x-auto pb-1 lg:grid lg:max-h-[34rem] lg:grid-cols-1 lg:overflow-x-hidden lg:overflow-y-auto lg:pe-1"
      >
        {slides.map((item, index) => {
          const selected = index === active;
          return (
            <button
              key={item.src}
              type="button"
              role="tab"
              id={`product-gallery-tab-${index}`}
              aria-selected={selected}
              aria-controls="product-gallery-panel"
              tabIndex={selected ? 0 : -1}
              ref={(el) => {
                tabRefs.current[index] = el;
              }}
              onClick={() => go(index)}
              onPointerEnter={() => preload(item.src)}
              onFocus={() => preload(item.src)}
              className={`flex min-h-[46px] min-w-[15rem] items-center gap-3 rounded-xl border p-2 pe-3 text-start transition-[border-color,background-color,opacity] duration-200 sm:min-w-[16rem] lg:min-w-0 ${
                selected
                  ? 'border-[var(--m-teal-mid)] bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)]'
                  : 'border-[var(--m-line)] bg-white text-[var(--m-body)] hover:border-[var(--m-teal-mid)]'
              }`}
            >
              <img
                src={item.src}
                alt=""
                aria-hidden
                loading="lazy"
                decoding="async"
                fetchPriority="low"
                width={128}
                height={72}
                className="h-11 w-[4.5rem] shrink-0 rounded-lg border border-[var(--m-line)] bg-[var(--m-night)] object-cover object-top"
              />
              <span className="min-w-0 flex-1 whitespace-normal break-words text-start text-[0.82rem] font-semibold leading-5">{item.title}</span>
              <span
                aria-hidden
                className={`tnum hidden h-6 w-6 shrink-0 items-center justify-center rounded-full text-[0.62rem] font-extrabold lg:flex ${
                  selected ? 'bg-[var(--m-teal)] text-white' : 'bg-[var(--m-cream)] text-[var(--m-body)]'
                }`}
              >
                {String(index + 1).padStart(2, '0')}
              </span>
            </button>
          );
        })}
      </div>
      <p className="text-[0.76rem] leading-5 st-faint lg:col-span-2">{t.galleryHint}</p>
    </div>
  );
}

/** Plan features are internal catalog slugs (`asset.library`). Show the
 *  localized capability name from the dictionary; only a slug the dictionary
 *  does not know yet falls back to its raw code — never to a raw key. */
function planFeatureName(t: Dict, slug: string): string | null {
  const label = t[`saasFeature_${slug.replace(/\./g, '_')}` as keyof Dict];
  return typeof label === 'string' && label.trim().length > 0 ? label : null;
}

export function LandingPage() {
  const { t } = useLang();
  const [menuOpen, setMenuOpen] = useState(false);
  const menuBtnRef = useRef<HTMLButtonElement | null>(null);
  const sheetCloseBtnRef = useRef<HTMLButtonElement | null>(null);
  const rootRef = useRef<HTMLDivElement | null>(null);
  const wasMenuOpen = useRef(false);
  const reduceMotion = useReducedMotion();

  // The header is deliberately static: no scroll listener, no compact width,
  // no blur, and no state that changes on scroll. Sticky positioning stays on
  // the compositor, so scrolling never triggers a React render or a layout.

  // Escape closes the sheet and returns focus to the trigger. This is the only
  // document-level listener the header owns, and it exists only while open.
  useEffect(() => {
    if (!menuOpen) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMenuOpen(false);
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [menuOpen]);

  // While the mobile sheet (aria-modal) is open, the background page must not
  // receive focus or interaction: inert the header and main. The sheet lives
  // outside both, so its links and controls stay fully operable.
  useEffect(() => {
    const headerEl = document.querySelector('header');
    const mainEl = document.querySelector('main');
    // The footer sits after </main>, so it must be inerted too — otherwise
    // Tab walks out of the modal sheet into footer links that render beneath
    // the fixed overlay.
    const footerEl = document.querySelector('footer');
    const targets = [headerEl, mainEl, footerEl];
    if (!menuOpen) {
      targets.forEach((el) => el?.removeAttribute('inert'));
      return;
    }
    targets.forEach((el) => el?.setAttribute('inert', ''));
    return () => {
      targets.forEach((el) => el?.removeAttribute('inert'));
    };
  }, [menuOpen]);

  // Mobile sheet: lock body scroll while open, move focus into the sheet on
  // open, and hand focus back to the toggle on close (Escape, a link, or the
  // sheet's own close button). A viewport that crosses into xl while the sheet
  // is open hides the sheet, so the menu state closes itself.
  useEffect(() => {
    if (!menuOpen) {
      if (wasMenuOpen.current) {
        wasMenuOpen.current = false;
        menuBtnRef.current?.focus();
      }
      return;
    }
    wasMenuOpen.current = true;
    const raf = requestAnimationFrame(() => sheetCloseBtnRef.current?.focus());
    const prevOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const mq = window.matchMedia('(min-width: 1280px)');
    const onMq = (event: MediaQueryListEvent) => {
      if (event.matches) setMenuOpen(false);
    };
    mq.addEventListener('change', onMq);
    return () => {
      cancelAnimationFrame(raf);
      document.body.style.overflow = prevOverflow;
      mq.removeEventListener('change', onMq);
    };
  }, [menuOpen]);

  // In-page anchors: below-the-fold sections defer their layout, so the
  // document can grow while the browser is still travelling to a #hash. A
  // single computed offset then lands hundreds of pixels short on narrow
  // screens. Instead of guessing, scroll to the target's margin box and keep
  // re-measuring its live rect for a short settle window, correcting only
  // while deferred sections above it resolve to their real height.
  useEffect(() => {
    const root = rootRef.current;
    if (!root) return;
    let frame = 0;
    let stop = true;

    const settle = (target: HTMLElement) => {
      if (frame) cancelAnimationFrame(frame);
      stop = false;
      const margin = Number.parseFloat(getComputedStyle(target).scrollMarginTop) || 0;
      const started = performance.now();
      let stable = 0;
      const tick = () => {
        if (stop) return;
        const delta = target.getBoundingClientRect().top - margin;
        if (Math.abs(delta) > 1) {
          window.scrollBy({ top: delta, behavior: 'instant' as ScrollBehavior });
          stable = 0;
        } else if (++stable >= 2) {
          stop = true;
          return;
        }
        if (performance.now() - started > 2000) {
          stop = true;
          return;
        }
        frame = requestAnimationFrame(tick);
      };
      // Wait one frame so a closing mobile sheet has released the body scroll
      // lock and any state-driven layout has committed, then place and verify.
      frame = requestAnimationFrame(() => {
        if (stop) return;
        target.scrollIntoView({ block: 'start', behavior: 'instant' as ScrollBehavior });
        frame = requestAnimationFrame(tick);
      });
      if (target.hasAttribute('tabindex')) target.focus({ preventScroll: true });
    };

    const onDocumentClick = (event: MouseEvent) => {
      if (
        event.defaultPrevented ||
        event.button !== 0 ||
        event.metaKey ||
        event.ctrlKey ||
        event.shiftKey ||
        event.altKey
      ) {
        return;
      }
      const link = (event.target as Element | null)?.closest?.('a[href^="#"]');
      if (!(link instanceof HTMLAnchorElement) || !root.contains(link)) return;
      const id = decodeURIComponent((link.getAttribute('href') ?? '').slice(1));
      if (!id) return;
      const target = document.getElementById(id);
      if (!target) return;
      event.preventDefault();
      // Same-page entry, matching a native anchor click, without letting the
      // browser scroll against layout that is still resolving.
      history.pushState(null, '', `#${id}`);
      settle(target);
    };

    const onPopState = () => {
      const id = decodeURIComponent(location.hash.slice(1));
      const target = id ? document.getElementById(id) : null;
      if (target) settle(target);
    };

    const onInitialHash = () => {
      const id = decodeURIComponent(location.hash.slice(1));
      const target = id ? document.getElementById(id) : null;
      if (target) settle(target);
    };

    document.addEventListener('click', onDocumentClick);
    window.addEventListener('popstate', onPopState);
    onInitialHash();
    return () => {
      stop = true;
      if (frame) cancelAnimationFrame(frame);
      document.removeEventListener('click', onDocumentClick);
      window.removeEventListener('popstate', onPopState);
    };
  }, []);

  const navLinks: { href: string; label: string }[] = [
    { href: '#capabilities', label: t.navCapabilities },
    { href: '#platform', label: t.navPlatform },
    { href: '#journey', label: t.navJourney },
    { href: '#workflow', label: t.navWorkflow },
    { href: '#tour', label: t.navTour },
    { href: '#studio', label: t.navStudio },
    { href: '#ai', label: t.navAi },
    { href: '#integrations', label: t.navIntegrations },
    { href: '#security', label: t.navSecurity },
  ];
  // Five destinations in the bar: the catalogue, the two work surfaces, AI and
  // security. Everything else stays reachable from the mobile sheet and footer.
  const headerLinks = HEADER_LINKS.map((id) => navLinks.find((link) => link.href === `#${id}`)!);

  const gallerySlides: GallerySlide[] = [
    { src: '/landing/ops-overview.png', title: t.gallery1Title, body: t.gallery1Body },
    { src: '/landing/cases.png', title: t.gallery2Title, body: t.gallery2Body },
    { src: '/landing/case-detail.png', title: t.gallery3Title, body: t.gallery3Body },
    { src: '/landing/production-board.png', title: t.gallery4Title, body: t.gallery4Body },
    { src: '/landing/digital-studio.png', title: t.gallery5Title, body: t.gallery5Body },
    { src: '/landing/precision-measurement.png', title: t.gallery6Title, body: t.gallery6Body },
    { src: '/landing/mesh-intelligence.png', title: t.gallery7Title, body: t.gallery7Body },
    { src: '/landing/dentist-portal.png', title: t.gallery8Title, body: t.gallery8Body },
    { src: '/landing/analytics.png', title: t.gallery9Title, body: t.gallery9Body },
  ];

  const capabilityGroups = [
    { title: t.cap1Title, items: [t.cap1a, t.cap1b, t.cap1c, t.cap1d] },
    { title: t.cap2Title, items: [t.cap2a, t.cap2b, t.cap2c, t.cap2d] },
    { title: t.cap3Title, items: [t.cap3a, t.cap3b, t.cap3c, t.cap3d] },
    { title: t.cap4Title, items: [t.cap4a, t.cap4b, t.cap4c, t.cap4d] },
    { title: t.cap5Title, items: [t.cap5a, t.cap5b, t.cap5c, t.cap5d] },
    { title: t.cap6Title, items: [t.cap6a, t.cap6b, t.cap6c, t.cap6d] },
    { title: t.cap7Title, items: [t.cap7a, t.cap7b, t.cap7c, t.cap7d] },
    { title: t.cap8Title, items: [t.cap8a, t.cap8b, t.cap8c, t.cap8d] },
    { title: t.cap9Title, items: [t.cap9a, t.cap9b, t.cap9c, t.cap9d] },
    { title: t.cap10Title, items: [t.cap10a, t.cap10b, t.cap10c, t.cap10d] },
  ];

  const showcases = [
    { title: t.sc1Title, body: t.sc1Body, anchor: '#workflow', kind: 'intake' as const, state: 'live' as const },
    { title: t.sc2Title, body: t.sc2Body, anchor: '#workflow', kind: 'flow' as const, state: 'live' as const },
    { title: t.sc3Title, body: t.sc3Body, anchor: '#studio', kind: 'studio' as const, state: 'live' as const },
    { title: t.sc4Title, body: t.sc4Body, anchor: '#security', kind: 'qc' as const, state: 'live' as const },
  ];

  const steps = [
    { title: t.step1Title, body: t.step1Body },
    { title: t.step2Title, body: t.step2Body },
    { title: t.step3Title, body: t.step3Body },
    { title: t.step4Title, body: t.step4Body },
  ];

  const faqs = [
    { q: t.faq1Q, a: t.faq1A },
    { q: t.faq2Q, a: t.faq2A },
    { q: t.faq3Q, a: t.faq3A },
    { q: t.faq4Q, a: t.faq4A },
    { q: t.faq5Q, a: t.faq5A },
    { q: t.faq6Q, a: t.faq6A },
    { q: t.faq7Q, a: t.faq7A },
    { q: t.faq8Q, a: t.faq8A },
    { q: t.faq9Q, a: t.faq9A },
  ];

  const concerns = [
    { title: t.prob1Title, body: t.prob1Body },
    { title: t.prob2Title, body: t.prob2Body },
    { title: t.prob3Title, body: t.prob3Body },
    { title: t.prob4Title, body: t.prob4Body },
  ];

  const roles = [
    { title: t.role1Title, body: t.role1Body, state: 'live' as const },
    { title: t.role2Title, body: t.role2Body, state: 'live' as const },
    { title: t.role3Title, body: t.role3Body, state: 'live' as const },
    { title: t.role4Title, body: t.role4Body, state: 'planned' as const },
    { title: t.role5Title, body: t.role5Body, state: 'planned' as const },
  ];

  const aiConcepts = [
    { title: t.aiC1Title, body: t.aiC1Body },
    { title: t.aiC2Title, body: t.aiC2Body },
    { title: t.aiC3Title, body: t.aiC3Body },
  ];

  // Real format surface only. Availability is explained in the section note,
  // not repeated as status badges on every row.
  const integrations = [
    { name: 'STL' },
    { name: 'OBJ' },
    { name: 'PLY' },
    { name: 'GLB / glTF' },
    { name: t.intCadRow },
  ];

  // Footer destinations: three tight groups of 3-4, ordered to follow DOM
  // order so reading a column walks the page downward.
  const footerProduct = [
    { href: '#capabilities', label: t.navCapabilities },
    { href: '#platform', label: t.navPlatform },
    { href: '#pricing', label: t.footerPricing },
    { href: '#security', label: t.navSecurity },
  ];
  const footerWorkspace = [
    { href: '#journey', label: t.navJourney },
    { href: '#workflow', label: t.navWorkflow },
    { href: '#tour', label: t.navTour },
  ];
  const footerDigital = [
    { href: '#studio', label: t.navStudio },
    { href: '#integrations', label: t.navIntegrations },
    { href: '#ai', label: t.navAi },
  ];

  return (
    <div id="top" ref={rootRef} className="marketing min-h-dvh">
      <SeoHead title={`${t.appName} — ${t.heroTitle}`} description={t.heroSub} faqs={faqs} />
      {/* Header: a single static surface. No scroll listeners, no compact
          state, no blur and no width animation — the bar never changes size or
          paint cost while scrolling. Links animate opacity only. */}
      <header className="sticky top-0 z-40 border-b border-white/10 bg-[#07172b]">
        <a
          href="#landing-main"
          className="sr-only focus:not-sr-only focus:absolute focus:start-4 focus:top-4 focus:z-50 focus:rounded-full focus:bg-[var(--m-cyan)] focus:px-4 focus:py-2 focus:text-[0.85rem] focus:font-bold focus:text-[#06263b]"
        >
          {t.skipToContent}
        </a>
        <div className="mx-auto flex h-16 w-full max-w-6xl items-center gap-2 px-4 sm:h-[4.5rem] sm:px-6">
          <Link to="/welcome" aria-label={t.appName} className="inline-flex min-h-11 shrink-0 items-center rounded-lg">
            <Wordmark dark />
          </Link>
          <nav aria-label={t.siteNav} className="mx-auto hidden items-center gap-0.5 xl:flex">
            {headerLinks.map((link) => (
              <a
                key={link.href}
                href={link.href}
                className="inline-flex min-h-11 items-center rounded-full px-3.5 text-[0.85rem] font-semibold text-white opacity-70 transition-opacity duration-150 ease-out hover:opacity-100 focus-visible:opacity-100"
              >
                {link.label}
              </a>
            ))}
          </nav>
          <div className="ms-auto flex items-center gap-1.5 xl:ms-0">
            <div className="hidden sm:block">
              <LanguageSelect compact dark quiet />
            </div>
            <Link
              to="/login"
              className="hidden min-h-11 items-center rounded-full px-3 text-[0.84rem] font-semibold text-white opacity-75 transition-opacity duration-150 ease-out hover:opacity-100 focus-visible:opacity-100 md:inline-flex"
            >
              {t.login}
            </Link>
            <Link
              to="/register"
              className="inline-flex min-h-11 items-center rounded-full bg-[var(--m-cyan)] px-4 text-[0.83rem] font-extrabold text-[#06263b] transition-colors duration-150 ease-out hover:bg-white"
            >
              {t.walkthrough}
            </Link>
            <button
              ref={menuBtnRef}
              type="button"
              onClick={() => setMenuOpen((v) => !v)}
              aria-label={menuOpen ? t.close : t.menu}
              aria-expanded={menuOpen}
              aria-controls="marketing-mobile-nav"
              className="ms-1 inline-flex h-11 w-11 items-center justify-center rounded-full border border-white/15 text-white transition-opacity duration-150 ease-out hover:opacity-75 xl:hidden"
            >
              <svg aria-hidden viewBox="0 0 20 20" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth={1.8}>
                <path d="M4 6.5h12M4 13.5h12" strokeLinecap="round" />
              </svg>
            </button>
          </div>
        </div>
      </header>

      {/* Mobile sheet: the same anchors, one column, no decorative rail. */}
      {menuOpen ? (
        <motion.div
          id="marketing-mobile-nav"
          role="dialog"
          aria-modal="true"
          aria-label={t.siteNav}
          initial={reduceMotion ? false : { opacity: 0, y: -8 }}
          animate={{ opacity: 1, y: 0 }}
          transition={reduceMotion ? { duration: 0 } : { duration: 0.22, ease: 'easeOut' }}
          className="fixed inset-0 z-50 overflow-y-auto bg-[#07172b] xl:hidden"
        >
          <div
            aria-hidden
            className="pointer-events-none fixed inset-0 bg-[radial-gradient(80%_50%_at_50%_0%,rgb(94_234_212/0.1),transparent_70%)]"
          />
          <div className="relative mx-auto flex min-h-dvh w-full max-w-2xl flex-col px-6 pb-[max(1.25rem,env(safe-area-inset-bottom))] pt-[max(1rem,env(safe-area-inset-top))] sm:px-8">
            <div className="flex items-center justify-between gap-3">
              <Wordmark dark />
              <button
                ref={sheetCloseBtnRef}
                type="button"
                onClick={() => setMenuOpen(false)}
                aria-label={t.close}
                className="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-white/15 text-white transition-opacity duration-150 ease-out hover:opacity-75"
              >
                <svg aria-hidden viewBox="0 0 20 20" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth={1.8}>
                  <path d="M5 5l10 10M15 5 5 15" strokeLinecap="round" />
                </svg>
              </button>
            </div>
            <nav aria-label={t.siteNav} className="mt-8 flex-1">
              <ul className="border-t border-white/10">
                {navLinks.map((link, index) => (
                  <li key={link.href}>
                    <a
                      href={link.href}
                      onClick={() => setMenuOpen(false)}
                      className="flex min-h-[56px] items-center justify-between gap-4 border-b border-white/10 text-[1.15rem] font-bold text-white/85 transition-opacity duration-150 ease-out hover:opacity-70"
                    >
                      <span>{link.label}</span>
                      <span aria-hidden className="tnum text-[0.65rem] font-bold text-white/30">
                        {String(index + 1).padStart(2, '0')}
                      </span>
                    </a>
                  </li>
                ))}
              </ul>
            </nav>
            <div className="mt-6 border-t border-white/10 pt-4">
              <LanguageSelect compact dark quiet />
              <div className="mt-3 grid grid-cols-2 gap-2">
                <Link
                  to="/login"
                  onClick={() => setMenuOpen(false)}
                  className="inline-flex min-h-12 items-center justify-center rounded-full border border-white/20 text-[0.9rem] font-bold text-white transition-opacity duration-150 ease-out hover:opacity-75"
                >
                  {t.login}
                </Link>
                <Link
                  to="/register"
                  onClick={() => setMenuOpen(false)}
                  className="inline-flex min-h-12 items-center justify-center rounded-full bg-[var(--m-cyan)] text-[0.9rem] font-extrabold text-[#06263b] transition-colors duration-150 ease-out hover:bg-white"
                >
                  {t.walkthrough}
                </Link>
              </div>
            </div>
          </div>
        </motion.div>
      ) : null}

      <main id="landing-main" tabIndex={-1}>
        {/* Hero: the thesis and one specimen stage. A single calm entrance,
            a static 3D viewport in a ledger frame, and one honest caption —
            no floating chips, no measurement guides, no scroll-linked motion. */}
        <section className="m-night relative overflow-hidden">
          <div aria-hidden className="m-night-grid absolute inset-0" />
          <div aria-hidden className="dl-grain absolute inset-0" />
          {/* Engraved plate watermark: the molar figure etched faintly behind
              the hero, centered so both directions share the composition. */}
          <MolarEngraving className="pointer-events-none absolute -bottom-48 left-1/2 h-[42rem] w-auto max-w-none -translate-x-1/2 text-[var(--m-cyan)] opacity-[0.15]" />

          <div className="relative mx-auto grid w-full max-w-6xl items-center gap-12 px-4 pb-16 pt-12 sm:px-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)] lg:gap-14 lg:pb-24 lg:pt-20">
            <motion.div
              initial={reduceMotion ? false : 'hidden'}
              animate="show"
              variants={{ hidden: {}, show: { transition: { staggerChildren: 0.08, delayChildren: 0.05 } } }}
            >
              <motion.p
                variants={{
                  hidden: { opacity: 0, y: 12 },
                  show: { opacity: 1, y: 0, transition: { duration: 0.45, ease: 'easeOut' } },
                }}
              >
                <span className="inline-flex items-center gap-1.5 rounded-full border border-[var(--m-night-line)] bg-white/5 px-3.5 py-1.5 text-[0.76rem] font-bold text-[var(--m-cyan)]">
                  <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-cyan)]" />
                  {t.heroEyebrow}
                </span>
              </motion.p>
              <motion.h1
                variants={{
                  hidden: { opacity: 0, y: 16 },
                  show: { opacity: 1, y: 0, transition: { duration: 0.5, ease: 'easeOut' } },
                }}
                className="m-display relative mt-5 text-balance text-[2.6rem] font-extrabold leading-[1.08] text-white sm:text-[3.4rem] lg:text-[3.9rem]"
              >
                {t.heroTitle}
              </motion.h1>
              <motion.p
                variants={{
                  hidden: { opacity: 0, y: 12 },
                  show: { opacity: 1, y: 0, transition: { duration: 0.45, ease: 'easeOut' } },
                }}
                className="mt-6 max-w-xl text-[1.02rem] leading-8 text-[var(--m-night-body)]"
              >
                {t.heroSub}
              </motion.p>
              <motion.div
                variants={{
                  hidden: { opacity: 0, y: 12 },
                  show: { opacity: 1, y: 0, transition: { duration: 0.45, ease: 'easeOut' } },
                }}
                className="mt-9 flex flex-wrap items-center gap-3"
              >
                <Link to="/register" className="m-btn m-btn-night min-h-[52px]">
                  {t.heroCtaPrimary}
                  <span aria-hidden className="m-btn-arrow">
                    <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-4 w-4 rtl:-scale-x-100">
                      <path d="M3.5 8h9M9.5 4.5 13 8l-3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                  </span>
                </Link>
                <Link to="/login" className="m-btn-ghost m-btn-night min-h-[52px]">
                  {t.heroCtaSecondary}
                </Link>
              </motion.div>
              <motion.p
                variants={{ hidden: { opacity: 0 }, show: { opacity: 1, transition: { duration: 0.45 } } }}
                className="mt-5 text-xs leading-6 text-[var(--m-night-body)] opacity-80"
              >
                {t.heroNote}
              </motion.p>
            </motion.div>

            <div className="min-w-0">
              <div className="relative overflow-hidden rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-[rgb(6_18_34/0.6)]">
                <PlateCorners />
                <div className="relative h-[420px] sm:h-[520px] lg:h-[600px]">
                  <HeroStage label={t.hero3dLabel} loading={t.loading} />
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[var(--m-night-line)] px-4 py-3">
                  <p className="tnum text-[0.72rem] font-semibold text-[var(--m-night-body)]">
                    {t.hero3dLabel}
                  </p>
                  <a href="#studio" className="inline-flex min-h-11 items-center text-[0.72rem] font-bold text-[var(--m-cyan)] hover:text-white">
                    {t.sc3Title}
                  </a>
                </div>
              </div>
            </div>
          </div>
        </section>

        {/* Product gallery: real software captures on the first paper sheet,
            overlapping the midnight hero. Navigable by click or keyboard. */}
        <section aria-label={t.galleryEyebrow} className="m-sheet bg-[var(--m-paper)]">
          <div className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-20">
            <div className="max-w-3xl">
              <Eyebrow>{t.galleryEyebrow}</Eyebrow>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                {t.galleryTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.gallerySub}</p>
            </div>
            <ProductGallery slides={gallerySlides} />
          </div>
        </section>

        {/* Capability catalogue: a deck of ten 3D cards, one per real module
            group. Same copy and order as the ledger before it — entrance rises
            once per row, pointer tilt leans the card on fine pointers, glare
            and lift on hover. Static under reduced motion. */}
        <section id="capabilities" className="scroll-mt-24 bg-[var(--m-cream)]">
          <Hairline />
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="grid gap-10 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)] lg:gap-16">
              <div className="lg:sticky lg:top-24 lg:max-h-[calc(100dvh-7rem)] lg:self-start lg:overflow-y-auto lg:overscroll-contain">
                <Eyebrow>{t.capEyebrow}</Eyebrow>
                <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                  {t.capTitle}
                </WipeHeading>
                <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.capSub}</p>
                <p className="mt-6 max-w-3xl text-[0.8rem] leading-6 st-faint">{t.capNote}</p>
              </div>
              <CapabilityCards groups={capabilityGroups} />
            </div>
          </div>
        </section>

        {/* Workspace preview: the demo case board, explicitly labeled. */}
        <section aria-label={t.demoBadge} className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
          <CasePreview />
        </section>

        {/* Problems: four concerns as a calm editorial ledger — one column,
            hairline separators, mono ordinals. Static by design, so the page
            stays readable at a glance. */}
        <section className="m-no-defer mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
          <div className="max-w-3xl">

            <div className="mt-4">
              <Eyebrow>{t.probEyebrow}</Eyebrow>
            </div>
            <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
              {t.probTitle}
            </WipeHeading>
            <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.probSub}</p>
          </div>
          <ProblemList items={concerns} />
        </section>

        {/* Pillars */}
        <section id="platform" className="mx-auto w-full max-w-6xl scroll-mt-20 px-4 py-24 sm:px-6">
          <div className="max-w-3xl">

            <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
              {t.pillarsTitle}
            </WipeHeading>
            <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.pillarsSub}</p>
          </div>
          <div className="mt-12 grid gap-4 md:grid-cols-2">
            {[
              { title: t.pillarLabTitle, body: t.pillarLabBody, anchor: '#workflow' },
              { title: t.pillarDigitalTitle, body: t.pillarDigitalBody, anchor: '#studio' },
            ].map((pillar, index) => (
              <article
                key={pillar.title}
                className={`m-frame flex flex-col p-7 ${
                  index === 0 ? 'bg-[var(--m-teal-soft)]' : 'bg-white'
                }`}
              >

                <h3 className="mt-4 text-[1.15rem] font-bold">{pillar.title}</h3>
                <p className="mt-2 flex-1 text-[0.94rem] leading-7 text-[var(--m-body)]">{pillar.body}</p>
                <a href={pillar.anchor} aria-label={`${t.readMore} — ${pillar.title}`} className="m-link mt-5 inline-flex min-h-11 items-center self-start text-sm font-bold">
                  {t.readMore}
                </a>
              </article>
            ))}
          </div>
        </section>

        {/* Order journey (interactive stepper with honest statuses) */}
        <section id="journey" className="scroll-mt-20 bg-white">
          <Hairline />
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">
              <Eyebrow>{t.journeyEyebrow}</Eyebrow>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                {t.journeyTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.journeySub}</p>
            </div>
            <Journey />
          </div>
        </section>

        {/* Showcases */}
        <section id="workflow" className="scroll-mt-20 bg-[var(--m-cream)]">
          <Hairline />
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">
              <Eyebrow>{t.scEyebrow}</Eyebrow>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                {t.scTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.scSub}</p>
              {/* Status key: the same LIVE / PARTIAL / PLANNED vocabulary used
                  across this page, so the chip row below is never decorative. */}
              <p className="mt-5 flex flex-wrap items-center gap-2">
                <StatusChip state="live" />
                <StatusChip state="partial" />
                <StatusChip state="planned" />
              </p>
            </div>

            <div className="mt-10 flex flex-col gap-6">
              {showcases.map((showcase, index) => (
                <article
                  key={showcase.title}
                  className="group relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--m-line)] bg-white shadow-[0_1px_2px_rgb(10_10_10/0.04),0_26px_60px_-42px_rgb(8_59_61/0.35)] transition-[box-shadow,border-color] duration-[var(--dur-panel)] ease-[var(--ease-out)] hover:border-[var(--m-teal-mid)]"
                >
                  <div className="grid min-w-0 items-center gap-6 p-4 sm:p-6 md:grid-cols-2 md:gap-10 lg:p-7">
                    <div className={`min-w-0 ${index % 2 === 1 ? 'md:order-2' : ''}`}>
                      <div className="flex flex-wrap items-center gap-2">
                        <span aria-hidden className="tnum inline-flex h-7 min-w-7 items-center justify-center rounded-full border border-[var(--m-teal-mid)]/50 bg-[var(--m-teal-soft)] px-2 text-[0.68rem] font-extrabold text-[var(--m-teal-deep)]">
                          {String(index + 1).padStart(2, '0')}
                        </span>
                        <StatusChip state={showcase.state} />
                        <span className="inline-flex items-center rounded-full border border-[var(--m-line)] bg-[var(--m-cream)] px-2 py-0.5 text-[0.62rem] font-bold uppercase tracking-wide st-faint">
                          {t.demoBadge}
                        </span>
                      </div>
                      <h3 className="mt-3 text-[1.3rem] font-bold">{showcase.title}</h3>
                      <p className="mt-2 text-[0.95rem] leading-7 text-[var(--m-body)]">{showcase.body}</p>
                      <a href={showcase.anchor} aria-label={`${t.readMore} — ${showcase.title}`} className="m-link mt-3 inline-flex min-h-[44px] items-center text-sm font-bold">
                        {t.readMore}
                      </a>
                    </div>
                    <div className={`relative overflow-hidden rounded-[var(--r-md)] border border-[var(--m-line)] bg-white shadow-[0_1px_2px_rgb(10_10_10/0.04),0_14px_30px_-24px_rgb(8_59_61/0.35)] ${index % 2 === 1 ? 'md:order-1' : ''}`}>
                      <div className="flex items-center justify-between border-b border-[var(--m-line)] bg-white px-3 py-2">
                        <span className="flex gap-1">
                          {[1, 2, 3].map((dot) => (
                            <span key={dot} aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--m-line)]" />
                          ))}
                        </span>
                        <span aria-hidden className="h-px flex-1 bg-[var(--m-line)] mx-3" />
                      </div>
                      {/* Illustrative mock preview: the heading/body above carry the
                          meaning, so this stays out of the accessibility tree. */}
                      <div aria-hidden="true" className="m-grid-bg min-h-[240px] bg-[#f6faf9] p-4">
                        {showcase.kind === 'intake' ? (
                          <div className="grid grid-cols-2 gap-2 text-[0.72rem]">
                            {[
                              { label: t.clinic, value: 'Northside Dental', ltr: true },
                              { label: t.dueDate, value: t.demoToday },
                              { label: t.tooth, value: '21 · 22', ltr: true },
                              { label: t.shade, value: 'A2', ltr: true },
                              { label: t.material, value: 'Zirconia', ltr: true },
                              { label: t.priority, value: t.normal },
                            ].map((field) => (
                              <div key={field.label} className="rounded-md border border-[var(--m-line)] bg-white px-2.5 py-2">
                                <span className="block text-[0.62rem] font-semibold uppercase tracking-wide st-faint">{field.label}</span>
                                <span className="mt-0.5 block truncate font-semibold" dir={field.ltr ? 'ltr' : undefined}>
                                  {field.value}
                                </span>
                              </div>
                            ))}
                          </div>
                        ) : showcase.kind === 'flow' ? (
                          <ol className="flex flex-col gap-2">
                            {steps.map((step, i) => (
                              <li key={step.title} className="flex items-center gap-2 rounded-md border border-[var(--m-line)] bg-white px-2.5 py-2 text-[0.72rem]">
                                <span className={`flex h-4 w-4 items-center justify-center rounded-full text-[0.55rem] font-bold ${i < 3 ? 'bg-[var(--m-teal)] text-white' : 'border border-[var(--m-line)] text-[var(--ink-3)]'}`}>
                                  {i + 1}
                                </span>
                                <span className={i < 3 ? 'font-semibold' : 'st-mute'}>{step.title}</span>
                                {i === 2 ? <span className="ms-auto text-[0.6rem] font-bold text-[var(--m-teal)]">{t.demoInProduction}</span> : null}
                              </li>
                            ))}
                          </ol>
                        ) : showcase.kind === 'studio' ? (
                          <div className="flex h-[188px] items-center justify-center rounded-md border border-[var(--m-night-line)] bg-[radial-gradient(120%_100%_at_50%_0%,#14324f_0%,var(--m-night)_70%)]">
                            <svg viewBox="0 0 200 200" className="h-36 w-36" aria-hidden>
                              <path
                                d="M62 58c0-13 13-22 28-18 9 2 12 8 15 8h13c3 0 6-6 15-8 15-4 28 5 28 18 0 30-12 42-16 72-3 20-6 44-17 44-12 0-9-32-16-32s-4 32-16 32c-11 0-14-24-17-44-4-30-17-42-17-72Z"
                                fill="rgb(94 234 212 / 0.08)"
                                stroke="#5eead4"
                                strokeWidth="2.2"
                              />
                              <circle cx="118" cy="92" r="3.5" fill="#5eead4" />
                              <circle cx="146" cy="128" r="3.5" fill="#5eead4" />
                              <line x1="118" y1="92" x2="146" y2="128" stroke="#5eead4" strokeWidth="1.3" strokeDasharray="4 3" />
                            </svg>
                          </div>
                        ) : (
                          <ul className="flex flex-col gap-1.5 text-[0.72rem]">
                            {[t.faq3Q, t.sec3Title, t.sc4Body].map((label, i) => (
                              <li key={i} className="flex items-center gap-2 rounded-md border border-[var(--m-line)] bg-white px-2.5 py-2">
                                <span className={`flex h-4 w-4 items-center justify-center rounded-full text-[0.55rem] font-bold ${i === 0 ? 'bg-[var(--m-teal)] text-white' : 'border border-[var(--m-line)] text-[var(--ink-3)]'}`}>
                                  {i === 0 ? '✓' : i + 1}
                                </span>
                                <span className={i === 0 ? 'truncate font-semibold' : 'truncate st-mute'}>{label}</span>
                              </li>
                            ))}
                          </ul>
                        )}
                      </div>
                    </div>
                  </div>
                </article>
              ))}
            </div>
          </div>
        </section>

        {/* Product tour (interactive tabs, illustrative previews) */}
        <section id="tour" className="mx-auto w-full max-w-6xl scroll-mt-20 px-4 py-24 sm:px-6">
          <div className="max-w-3xl">
            <Eyebrow>{t.tourEyebrow}</Eyebrow>
            <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
              {t.tourTitle}
            </WipeHeading>
            <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.tourSub}</p>
          </div>
          <Tour />
        </section>

        {/* Signature 3D Studio showcase: dark stage, tall viewport, review rail.
            overflow-clip (not hidden) keeps the decor clipped WITHOUT becoming
            a scroll container — overflow-hidden would silently disable the
            sticky review rail inside StudioShowcase. */}
        <section id="studio" className="m-night m-sheet scroll-mt-20 overflow-clip">
          <div aria-hidden className="m-night-grid pointer-events-none absolute inset-x-0 top-0 h-24 opacity-60" />
          <div className="relative mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">
              <p className="flex items-center gap-2.5 text-[0.82rem] font-bold text-[var(--m-cyan)]">
                <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-cyan)]" />
                {t.navStudio}
              </p>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold text-white sm:text-[2.8rem]">
                {t.studioShowTitle}
              </WipeHeading>
              <p className="mt-4 max-w-2xl text-[1.02rem] leading-8 text-[var(--m-night-body)]">{t.studioShowSub}</p>
            </div>
            <div className="mt-12">
              <Suspense
                fallback={
                  <div role="status" aria-label={t.loading} className="h-[420px] w-full animate-pulse rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-white/5 motion-reduce:animate-none sm:h-[560px] lg:h-[620px]">
                    <span className="sr-only">{t.loading}</span>
                  </div>
                }
              >
                <StudioShowcase />
              </Suspense>
            </div>
          </div>
        </section>

        {/* How it works */}
        <section className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
          <div className="max-w-3xl">

            <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
              {t.howTitle}
            </WipeHeading>
            <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.howSub}</p>
          </div>
          <ol className="mt-12 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            {steps.map((step, index) => (
              <li
                key={step.title}
                className="relative rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white p-5"
              >
                <span className="flex h-9 w-9 items-center justify-center rounded-full bg-[var(--m-teal-soft)] text-sm font-extrabold text-[var(--m-teal-deep)]">
                  {index + 1}
                </span>
                <h3 className="mt-3 text-[1rem] font-bold">{step.title}</h3>
                <p className="mt-1.5 text-[0.88rem] leading-6 text-[var(--m-body)]">{step.body}</p>
              </li>
            ))}
          </ol>
        </section>

        {/* Integrations (format surface without status badges) */}
        <section id="integrations" className="scroll-mt-20 bg-[var(--m-cream)]">
          <Hairline />
          <div className="mx-auto grid w-full max-w-6xl gap-10 px-4 pb-24 pt-20 sm:px-6 lg:grid-cols-2">
            <div className="min-w-0">

              <WipeHeading className="m-display mt-3 text-[1.85rem] font-extrabold sm:text-[2.2rem]">
                {t.intTitle}
              </WipeHeading>
              <p className="mt-4 text-[0.98rem] leading-8 text-[var(--m-body)]">{t.intSub}</p>
              <p className="mt-4 rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white p-4 text-[0.85rem] leading-7 text-[var(--m-body)] shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
                {t.intNote}
              </p>
              <div aria-hidden className="mt-4 overflow-hidden rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white p-4 shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
                <svg viewBox="0 0 520 120" className="h-28 w-full">
                  <rect x="10" y="30" width="120" height="60" rx="10" fill="none" stroke="#0ea5a4" strokeWidth="1.8" />
                  <text x="70" y="55" textAnchor="middle" fontSize="13" fontWeight="700" fill="#0b3b3a">STL</text>
                  <text x="70" y="73" textAnchor="middle" fontSize="11" fill="#5b6b6b">OBJ · PLY</text>
                  <path d="M130 60 H 175" stroke="#0ea5a4" strokeWidth="2" />
                  <path d="M167 52 l10 8 l-10 8" fill="none" stroke="#0ea5a4" strokeWidth="2" />
                  <rect x="175" y="30" width="140" height="60" rx="10" fill="#0ea5a4" opacity="0.12" />
                  <rect x="175" y="30" width="140" height="60" rx="10" fill="none" stroke="#0ea5a4" strokeWidth="2" />
                  <text x="245" y="55" textAnchor="middle" fontSize="13" fontWeight="700" fill="#0b3b3a">{t.diagChecks}</text>
                  <text x="245" y="73" textAnchor="middle" fontSize="11" fill="#5b6b6b">{t.diagSniff}</text>
                  <path d="M315 60 H 360" stroke="#0ea5a4" strokeWidth="2" />
                  <path d="M352 52 l10 8 l-10 8" fill="none" stroke="#0ea5a4" strokeWidth="2" />
                  <rect x="360" y="30" width="150" height="60" rx="10" fill="none" stroke="#0ea5a4" strokeWidth="1.8" />
                  <text x="435" y="55" textAnchor="middle" fontSize="13" fontWeight="700" fill="#0b3b3a">{t.diagViewer}</text>
                  <text x="435" y="73" textAnchor="middle" fontSize="11" fill="#5b6b6b">{t.diagReviewOnly}</text>
                </svg>
              </div>
            </div>
            <ul className="grid min-w-0 content-start gap-2.5 sm:grid-cols-2 lg:grid-cols-1 xl:grid-cols-2">
              {integrations.map((row) => (
                <li
                  key={row.name}
                  className="group flex min-w-0 items-center justify-between gap-3 rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white px-4 py-3.5 shadow-[0_1px_2px_rgb(10_10_10/0.03)] transition-[border-color,box-shadow] motion-safe:duration-300 hover:border-[var(--m-teal-mid)]"
                >
                  <span className="min-w-0 truncate text-sm font-bold">{row.name}</span>
                  <svg aria-hidden viewBox="0 0 20 20" className="h-4 w-4 shrink-0 text-[var(--m-teal-mid)]" fill="none" stroke="currentColor" strokeWidth={1.7}>
                    <path d="M5 3.5h7l3 3v10H5zM12 3.5V7h3" strokeLinecap="round" strokeLinejoin="round" />
                  </svg>
                </li>
              ))}
            </ul>
          </div>
        </section>

        {/* AI: live rules + clearly-labeled concept previews */}
        <section id="ai" className="scroll-mt-20 bg-white">
          <Hairline />
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">
              <Eyebrow>{t.aiEyebrow}</Eyebrow>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                {t.aiTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.aiSub}</p>
            </div>
            <div className="m-frame mt-12 grid gap-0 overflow-hidden bg-[var(--m-cream)] shadow-[0_1px_2px_rgb(10_10_10/0.04),0_28px_64px_-44px_rgb(8_59_61/0.35)] md:grid-cols-2">
              <div className="relative border-b border-[var(--m-line)] p-6 sm:p-8 md:border-b-0 md:border-e">
                <span aria-hidden className="absolute inset-x-0 top-0 h-px bg-[linear-gradient(90deg,transparent,var(--m-teal-mid),transparent)]" />
                <StatusChip state="live" />
                <h3 className="mt-3 text-[1.2rem] font-bold">{t.aiRulesTitle}</h3>
                <p className="mt-2 text-[0.93rem] leading-7 text-[var(--m-body)]">{t.aiRulesBody}</p>
                <ul className="mt-4 flex flex-col gap-1.5 text-[0.78rem]">
                  {[t.aiRuleMissingShade, t.aiRuleNoModel, t.aiRuleDuePassed].map((row) => (
                    <li key={row} className="flex items-center gap-2.5 rounded-xl border border-[var(--m-line)] bg-white px-3 py-2.5 font-semibold shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
                      <span aria-hidden className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)]">
                        <svg viewBox="0 0 20 20" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth={2.6}>
                          <path d="M4.5 10.5l3.5 3.5 7-8" strokeLinecap="round" strokeLinejoin="round" />
                        </svg>
                      </span>
                      {row}
                    </li>
                  ))}
                </ul>
              </div>
              <div className="p-6 sm:p-8">
                <StatusChip state="planned" />
                <h3 className="mt-3 text-[1.2rem] font-bold">{t.aiPreviewBadge}</h3>
                <p className="mt-2 text-[0.85rem] leading-6 st-faint">{t.aiNoProvider}</p>
                <ul className="mt-4 flex flex-col gap-3">
                  {aiConcepts.map((concept) => (
                    <li key={concept.title} className="rounded-[var(--m-radius)] border border-dashed border-[var(--m-teal-mid)] bg-white p-4 shadow-[0_1px_2px_rgb(10_10_10/0.03)]">
                      <p className="text-[0.9rem] font-bold">{concept.title}</p>
                      <p className="mt-1 text-[0.85rem] leading-6 text-[var(--m-body)]">{concept.body}</p>
                    </li>
                  ))}
                </ul>
              </div>
            </div>
            <p className="mt-5 text-[0.85rem] leading-6 st-faint">{t.aiNote}</p>
          </div>
        </section>

        {/* Outcomes were rendered twice: the same three keys as a card grid here
            and again beside the closing action. The closing band owns them, so
            this duplicate block is gone rather than restyled. */}

        {/* Roles */}
        <section className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
          <div className="max-w-3xl">

            <div className="mt-4">
              <Eyebrow>{t.rolesEyebrow}</Eyebrow>
            </div>
            <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
              {t.rolesTitle}
            </WipeHeading>
            <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.rolesSub}</p>
            <p className="mt-3 text-[0.82rem] leading-6 st-faint">{t.roadmapHint}</p>
          </div>
          <ul className="mt-12 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {roles.map((role) => (
              <li
                key={role.title}
                className="group relative flex flex-col gap-1.5 rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white p-5 shadow-[0_1px_2px_rgb(10_10_10/0.03)] transition-[border-color,box-shadow] motion-safe:duration-300 hover:border-[var(--m-teal-mid)]"
              >
                <span
                  aria-hidden
                  className="absolute inset-x-5 top-0 h-px bg-[linear-gradient(90deg,transparent,var(--m-teal-mid),transparent)] opacity-0 transition-opacity motion-safe:duration-300 group-hover:opacity-100"
                />
                <div className="flex items-center justify-between gap-2">
                  <h3 className="text-[0.95rem] font-bold">{role.title}</h3>
                  <StatusChip state={role.state} />
                </div>
                <p className="text-[0.87rem] leading-6 text-[var(--m-body)]">{role.body}</p>
              </li>
            ))}
            <li className="relative flex flex-col justify-center gap-1.5 overflow-hidden rounded-[var(--m-radius)] bg-[linear-gradient(160deg,var(--m-teal-deep),#072f31)] p-5 text-white shadow-[0_24px_50px_-28px_rgb(8_59_61/0.8)]">
              <span aria-hidden className="pointer-events-none absolute -end-10 -top-12 h-40 w-40 rounded-full bg-[var(--m-cyan)]/10 blur-2xl" />
              <span className="relative text-[0.95rem] font-bold">{t.tourOpen}</span>
              <span className="relative text-[0.85rem] leading-6 text-[#cfe6e4]">{t.ctaSub}</span>
              <Link
                to="/register"
                className="m-btn m-btn-night relative mt-2 min-h-[44px] self-start"
              >
                {t.ctaButton}
                <span aria-hidden className="m-btn-arrow">
                  <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-3.5 w-3.5 rtl:-scale-x-100">
                    <path d="M3.5 8h9M9.5 4.5 13 8l-3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                  </svg>
                </span>
              </Link>
            </li>
          </ul>
        </section>

        {/* Pricing: the three real subscription plans from the code catalog
            (SaasPlanCatalog: starter / growth / enterprise). Prices are never
            invented — the price book is operator-published (PublishPlanPrice),
            so every tier states that no public price exists and points at
            account creation. Static by design: no motion, no badges, no
            availability claims. */}
        <section id="pricing" aria-label={t.pricingTitle} className="scroll-mt-20 bg-[var(--m-cream)]">
          <Hairline />
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">
              <Eyebrow>{t.pricingEyebrow}</Eyebrow>
              <WipeHeading className="m-display mt-3 text-[2rem] font-extrabold sm:text-[2.75rem]">
                {t.pricingTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[var(--m-body)]">{t.pricingSub}</p>
            </div>
            <div className="mt-12 grid gap-4 lg:grid-cols-3">
              {[
                {
                  name: t.pricingStarterName,
                  desc: t.pricingStarterDesc,
                  features: ['studio', 'asset.library', 'quality', 'api.access', 'webhooks'],
                  featured: false,
                },
                {
                  name: t.pricingGrowthName,
                  desc: t.pricingGrowthDesc,
                  features: [
                    'studio',
                    'asset.library',
                    'enterprise.branches',
                    'analytics.advanced',
                    'reporting.advanced',
                    'quality',
                    'workforce',
                    'api.access',
                    'webhooks',
                  ],
                  featured: true,
                },
                {
                  name: t.pricingEnterpriseName,
                  desc: t.pricingEnterpriseDesc,
                  features: [
                    'studio',
                    'asset.library',
                    'studio.3d.advanced',
                    'enterprise.branches',
                    'inventory.multiwarehouse',
                    'analytics.advanced',
                    'api.access',
                    'webhooks',
                    'quality',
                    'workforce',
                    'reporting.advanced',
                  ],
                  featured: false,
                },
              ].map((tier) => (
                <article
                  key={tier.name}
                  data-testid="pricing-tier"
                  className={`flex flex-col rounded-[var(--m-radius)] border bg-white p-6 shadow-[0_1px_2px_rgb(10_10_10/0.03)] transition-[border-color,box-shadow] motion-safe:duration-300 ${
                    tier.featured
                      ? 'border-[1.5px] border-[var(--m-teal-deep)] shadow-[0_1px_2px_rgb(10_10_10/0.04),0_28px_60px_-40px_rgb(8_59_61/0.45)]'
                      : 'border-[var(--m-line)] hover:border-[var(--m-teal-mid)]'
                  }`}
                >
                  <h3 className="m-display text-[1.35rem] font-extrabold">{tier.name}</h3>
                  <p className="mt-1.5 min-h-[3.5rem] text-[0.9rem] leading-7 text-[var(--m-body)]">{tier.desc}</p>
                  <p className="mt-4 rounded-xl border border-[var(--m-line)] bg-[var(--m-cream)] px-3.5 py-2.5 text-[0.8rem] leading-6 st-faint">
                    {t.sa_noPrice}
                  </p>
                  <p className="mt-5 text-[0.72rem] font-bold text-[var(--m-teal-deep)]">{t.pricingIncludes}</p>
                  <ul className="mt-2 flex flex-col gap-1.5">
                    {tier.features.map((feature) => {
                      const label = planFeatureName(t, feature);
                      return (
                        <li key={feature} className="flex items-start gap-2 text-[0.82rem] leading-6">
                          <span
                            aria-hidden
                            className="mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)]"
                          >
                            <svg viewBox="0 0 20 20" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth={2.6}>
                              <path d="M4.5 10.5l3.5 3.5 7-8" strokeLinecap="round" strokeLinejoin="round" />
                            </svg>
                          </span>
                          {label ? (
                            <span className="min-w-0 break-words text-[var(--m-body)]">{label}</span>
                          ) : (
                            <code
                              dir="ltr"
                              className="tnum min-w-0 break-all rounded-md border border-[var(--m-line)] bg-[var(--m-cream)] px-2 py-0.5 text-[0.75rem] font-semibold text-[var(--m-teal-deep)]"
                            >
                              {feature}
                            </code>
                          )}
                        </li>
                      );
                    })}
                  </ul>
                  <Link
                    to="/register"
                    aria-label={`${t.ctaButton} — ${tier.name}`}
                    className="m-btn mt-6 inline-flex min-h-[48px] w-full items-center justify-center"
                  >
                    {t.ctaButton}
                  </Link>
                </article>
              ))}
            </div>
            <p className="mt-6 max-w-3xl text-[0.8rem] leading-6 st-faint">{t.pricingNote}</p>
          </div>
        </section>

        {/* Security: deep-teal sheet overlapping the pricing band. */}
        <section id="security" className="m-sheet scroll-mt-20 bg-[var(--m-teal-darker)] text-white">
          <div className="mx-auto w-full max-w-6xl px-4 py-24 sm:px-6">
            <div className="max-w-3xl">

              <WipeHeading className="m-display mt-3 text-[1.85rem] font-extrabold sm:text-[2.4rem]">
                {t.secTitle}
              </WipeHeading>
              <p className="mt-4 text-[1rem] leading-8 text-[#cfe6e4]">{t.secSub}</p>
            </div>
            <div className="mt-12 grid gap-4 md:grid-cols-3">
              {[
                { title: t.sec1Title, body: t.sec1Body },
                { title: t.sec2Title, body: t.sec2Body },
                { title: t.sec3Title, body: t.sec3Body },
              ].map((item) => (
                <article
                  key={item.title}
                  className="group relative overflow-hidden rounded-[var(--m-radius)] border border-white/15 bg-white/5 p-6 shadow-[inset_0_1px_0_rgb(255_255_255/0.06)] transition-[background-color,border-color] motion-safe:duration-300 hover:border-[var(--m-cyan)]/35 hover:bg-white/[0.07]"
                >
                  <span
                    aria-hidden
                    className="absolute inset-x-6 top-0 h-px bg-[linear-gradient(90deg,transparent,color-mix(in_srgb,var(--m-cyan)_60%,transparent),transparent)]"
                  />
                  <h3 className="text-[1rem] font-bold">{item.title}</h3>
                  <p className="mt-2 text-[0.9rem] leading-7 text-[#cfe6e4]">{item.body}</p>
                </article>
              ))}
            </div>
            <div aria-hidden className="m-night-grid relative mt-8 overflow-hidden rounded-[var(--m-radius)] border border-white/15 bg-white/5 p-5 shadow-[inset_0_1px_0_rgb(255_255_255/0.06)]">
              <svg viewBox="0 0 640 110" className="h-24 w-full">
                <rect x="10" y="25" width="150" height="60" rx="10" fill="none" stroke="#5eead4" strokeWidth="1.6" />
                <text x="85" y="60" textAnchor="middle" fontSize="13" fontWeight="bold" fill="#ffffff">org</text>
                <path d="M160 55 H 200" stroke="#5eead4" strokeWidth="1.6" />
                <rect x="200" y="25" width="150" height="60" rx="10" fill="none" stroke="#5eead4" strokeWidth="1.6" />
                <text x="275" y="60" textAnchor="middle" fontSize="13" fontWeight="bold" fill="#ffffff">case</text>
                <path d="M350 55 H 390" stroke="#5eead4" strokeWidth="1.6" />
                <rect x="390" y="25" width="150" height="60" rx="10" fill="#5eead4" opacity="0.14" />
                <rect x="390" y="25" width="150" height="60" rx="10" fill="none" stroke="#5eead4" strokeWidth="2" />
                <text x="465" y="60" textAnchor="middle" fontSize="13" fontWeight="bold" fill="#ffffff">file</text>
                <path d="M540 55 H 580" stroke="#5eead4" strokeWidth="1.6" strokeDasharray="5 4" />
                <text x="610" y="60" fontSize="12" fill="#5eead4">404</text>
              </svg>
            </div>
          </div>
        </section>

        {/* FAQ */}
        <section className="mx-auto w-full max-w-4xl px-4 py-24 sm:px-6">
          <div className="max-w-2xl">
            <WipeHeading className="m-display text-[1.85rem] font-extrabold sm:text-[2.4rem]">
              {t.faqTitle}
            </WipeHeading>
          </div>
          <div className="mt-10 flex flex-col gap-3">
            {faqs.map((faq) => (
              <Faq key={faq.q} q={faq.q} a={faq.a} />
            ))}
          </div>
        </section>

        {/* Closing CTA: a midnight sheet overlapping the FAQ band. One
            headline, one action pair, and the three outcomes as a hairline spec
            list — the page's final editorial beat before the footer. */}
        <section className="m-night m-sheet overflow-hidden">
          <div aria-hidden className="dl-grain absolute inset-0" />
          <div aria-hidden className="pointer-events-none absolute inset-x-0 top-0 h-52 bg-[radial-gradient(70%_100%_at_50%_0%,rgb(94_234_212/0.1),transparent_72%)]" />

          <div className="relative mx-auto w-full max-w-6xl px-4 pt-20 pb-14 sm:px-6 sm:pt-28 sm:pb-16">
            <WipeHeading className="m-display max-w-[18ch] text-[2.4rem] font-extrabold text-white sm:text-[3.4rem] lg:text-[4rem]">
              {t.ctaTitle}
            </WipeHeading>

            <div className="mt-10 max-w-[52ch]">
              <p className="text-[1rem] leading-8 text-[var(--m-night-body)]">{t.ctaSub}</p>
              <div className="mt-8 flex flex-wrap items-center gap-x-5 gap-y-3">
                <Link
                  to="/register"
                  className="m-btn m-btn-night min-h-[52px] w-full min-[420px]:w-auto"
                >
                  {t.ctaButton}
                  <span aria-hidden className="m-btn-arrow">
                    <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-4 w-4 rtl:-scale-x-100">
                      <path d="M3.5 8h9M9.5 4.5 13 8l-3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                  </span>
                </Link>
                <MarketingSecondaryLink to="/login" tone="night" className="w-full min-[420px]:w-auto">
                  {t.heroCtaSecondary}
                </MarketingSecondaryLink>
              </div>
            </div>

            {/* Outcomes: a full-width trio under one rule. Each claim gets its
                own column and a normal reading measure — the old layout squeezed
                the body into a 24ch right-aligned sliver beside a lonely title. */}
            <ul className="mt-12 grid gap-x-10 gap-y-0 sm:grid-cols-3 sm:gap-y-8 sm:border-t sm:border-[var(--m-night-line)] sm:pt-8">
              {[
                { title: t.out1Title, body: t.out1Body },
                { title: t.out2Title, body: t.out2Body },
                { title: t.out3Title, body: t.out3Body },
              ].map((item) => (
                <li
                  key={item.title}
                  className="min-w-0 border-t border-[var(--m-night-line)] py-5 first:border-t-0 first:pt-0 sm:border-0 sm:py-0"
                >
                  <p className="text-[0.92rem] font-bold text-white">{item.title}</p>
                  <p className="mt-2 text-[0.84rem] leading-7 text-[var(--m-night-body)]">{item.body}</p>
                </li>
              ))}
            </ul>
          </div>
        </section>
      </main>

        {/* Footer: the quiet lower half of the closing midnight band. One
            compact block — brand and account actions on the inline start, a
            three-column destination index on the inline end, then a single
            meta row. Headers are the largest text in the index, links sit a
            step below them, and every column is 3-4 items so the rows read as
            an index rather than a stack of paragraphs. No second filled CTA
            (the closing band above owns the primary action), no numbered
            pseudo-sequence, no second oversized wordmark. */}
        <footer className="relative overflow-hidden bg-[var(--m-night)]">
          <div className="relative mx-auto w-full max-w-6xl px-4 pt-10 pb-8 sm:px-6 sm:pt-12">
            <div className="grid min-w-0 gap-10 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.35fr)] lg:items-start lg:gap-14">
              {/* Brand + actions */}
              <div className="min-w-0">
                <Link
                  to="/welcome"
                  className="inline-flex min-h-[44px] items-center rounded-lg"
                >
                  <Wordmark dark />
                </Link>
                <p className="mt-4 max-w-[38ch] text-[0.98rem] leading-7 text-[var(--m-night-body)]">
                  {t.footerTagline}
                </p>
                <div className="mt-6 flex flex-wrap items-center gap-x-4 gap-y-2">
                  <Link
                    to="/register"
                    className="inline-flex min-h-[44px] items-center gap-2 rounded-full border border-white/25 px-4 text-[0.85rem] font-bold text-white transition-colors motion-safe:duration-200 hover:border-[var(--m-cyan)] hover:text-[var(--m-cyan)]"
                  >
                    {t.walkthrough}
                    <svg aria-hidden viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-3.5 w-3.5 rtl:-scale-x-100">
                      <path d="M3.5 8h9M9.5 4.5 13 8l-3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                  </Link>
                  <Link
                    to="/login"
                    className="inline-flex min-h-[44px] items-center text-[0.85rem] font-semibold text-[var(--m-night-body)] underline decoration-transparent underline-offset-4 transition-colors motion-safe:duration-200 hover:text-white hover:decoration-[var(--m-cyan)]"
                  >
                    {t.login}
                  </Link>
                </div>
                <p className="mt-5 max-w-[42ch] text-[0.78rem] leading-6 text-[var(--m-night-body)]/85">
                  {t.footerNote}
                </p>
              </div>

              {/* Destination index: three columns, each <nav> named by its own
                  visible heading (the header is the label, so no duplicate
                  landmark names anywhere on the page). */}
              <div className="grid min-w-0 gap-x-8 gap-y-6 sm:grid-cols-3">
                <nav aria-labelledby="footer-product-heading" className="min-w-0 border-t border-[var(--m-night-line)] pt-3">
                  <p id="footer-product-heading" className="text-[0.9rem] font-extrabold text-white">
                    {t.footerGroupProduct}
                  </p>
                  <ul className="mt-2 flex flex-col">
                    {footerProduct.map((link) => (
                      <li key={link.href} className="min-w-0">
                        <a
                          href={link.href}
                          className="flex min-h-[44px] items-center text-[0.84rem] font-medium text-[var(--m-night-body)] underline decoration-transparent underline-offset-4 transition-colors motion-safe:duration-200 hover:text-white hover:decoration-[var(--m-cyan)]"
                        >
                          <bdi>{link.label}</bdi>
                        </a>
                      </li>
                    ))}
                  </ul>
                </nav>
                <nav aria-labelledby="footer-workspace-heading" className="min-w-0 border-t border-[var(--m-night-line)] pt-3">
                  <p id="footer-workspace-heading" className="text-[0.9rem] font-extrabold text-white">
                    {t.footerGroupWorkspace}
                  </p>
                  <ul className="mt-2 flex flex-col">
                    {footerWorkspace.map((link) => (
                      <li key={link.href} className="min-w-0">
                        <a
                          href={link.href}
                          className="flex min-h-[44px] items-center text-[0.84rem] font-medium text-[var(--m-night-body)] underline decoration-transparent underline-offset-4 transition-colors motion-safe:duration-200 hover:text-white hover:decoration-[var(--m-cyan)]"
                        >
                          <bdi>{link.label}</bdi>
                        </a>
                      </li>
                    ))}
                  </ul>
                </nav>
                <nav aria-labelledby="footer-digital-heading" className="min-w-0 border-t border-[var(--m-night-line)] pt-3">
                  <p id="footer-digital-heading" className="text-[0.9rem] font-extrabold text-white">
                    {t.footerGroupDigital}
                  </p>
                  <ul className="mt-2 flex flex-col">
                    {footerDigital.map((link) => (
                      <li key={link.href} className="min-w-0">
                        <a
                          href={link.href}
                          className="flex min-h-[44px] items-center text-[0.84rem] font-medium text-[var(--m-night-body)] underline decoration-transparent underline-offset-4 transition-colors motion-safe:duration-200 hover:text-white hover:decoration-[var(--m-cyan)]"
                        >
                          <bdi>{link.label}</bdi>
                        </a>
                      </li>
                    ))}
                  </ul>
                </nav>
              </div>
            </div>

            {/* Meta row: identity and status on the start edge, the two page
                controls on the end edge. Controls live here — not in a nav
                column — so the index stays pure navigation. */}
            <div className="mt-10 flex flex-wrap items-center justify-between gap-x-6 gap-y-3 border-t border-[var(--m-night-line)] pt-5">
              <p className="inline-flex items-center gap-2 text-[0.78rem] font-semibold text-[var(--m-night-body)]">
                <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-cyan)]" />
                <bdi>{t.appName}</bdi>
                <span aria-hidden className="mx-1 h-3 w-px bg-[var(--m-night-line)]" />
                <span className="font-medium">{t.demoBadge}</span>
              </p>
              <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
                <LanguageSelect compact dark quiet />
                <a
                  href="#top"
                  className="inline-flex min-h-[44px] items-center gap-1.5 rounded-full border border-white/25 px-4 text-[0.78rem] font-bold text-[var(--m-night-ink)] transition-colors motion-safe:duration-200 hover:border-[var(--m-cyan)] hover:text-[var(--m-cyan)]"
                >
                  {t.footerTop}
                  <svg aria-hidden viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.8} className="h-3.5 w-3.5">
                    <path d="M8 13V3M4.5 6.5 8 3l3.5 3.5" strokeLinecap="round" strokeLinejoin="round" />
                  </svg>
                </a>
              </div>
            </div>
          </div>
        </footer>
    </div>
  );
}
