// Shared authentication gateway: the cinematic entry to Morvariz.
//
// One luminous studio stage + one porcelain work sheet. The stage is an
// original, render-free composition: a static SVG molar (deep gradients,
// specular and contact shadow), a filter-baked ribbon field, a 64px
// measurement grid, film grain and a vignette. No WebGL, no licensed assets,
// no runtime SVG filters and no image requests beyond the two local SVGs.
// The stage is decorative by contract (aria-hidden); the form column owns the
// only h1 and every action.
//
// Mobile: the specimen becomes a compact band above the sheet (the sheet
// overlaps it with a rounded top, like the marketing sheets). Desktop: a
// two-column grid — stage start, sheet end (mirrored by direction in RTL).
// Motion is transform/opacity only and dies under prefers-reduced-motion.

import { useId } from 'react';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { motion, useReducedMotion } from 'motion/react';
import { ShieldCheck } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { LanguageSelect } from './ui';

export function BrandGlyph({ size = 34, tone = 'brand' }: { size?: number; tone?: 'brand' | 'light' }) {
  // Unique gradient id: the header and the panel can both render the mark.
  // Morvariz mark: a symmetric pearl-cradling molar — refined crown, enamel
  // shine, and a pearl dot at the lower right (the "morvarid" motif).
  const gid = useId();
  const light = tone === 'light';
  return (
    <svg aria-hidden viewBox="0 0 32 32" width={size} height={size} className="shrink-0">
      <defs>
        <linearGradient id={gid} x1="0" y1="0" x2="32" y2="32" gradientUnits="userSpaceOnUse">
          <stop offset="0" stopColor="#3D7BFF" />
          <stop offset="0.55" stopColor="#1D52DE" />
          <stop offset="1" stopColor="#1238A8" />
        </linearGradient>
        <radialGradient id={`${gid}-pearl`} cx="0.35" cy="0.3" r="0.9">
          <stop offset="0" stopColor="#ffffff" />
          <stop offset="0.55" stopColor="#eef3fd" />
          <stop offset="1" stopColor="#b9cdf3" />
        </radialGradient>
      </defs>
      <rect
        x="1"
        y="1"
        width="30"
        height="30"
        rx="10.5"
        fill={light ? 'rgb(7 17 32 / 0.42)' : `url(#${gid})`}
      />
      <rect
        x="2.25"
        y="2.25"
        width="27.5"
        height="27.5"
        rx="9.4"
        fill="none"
        stroke={light ? 'rgb(255 255 255 / 0.34)' : '#fff'}
        strokeOpacity={light ? 1 : 0.24}
        strokeWidth="1"
      />
      <path
        d="M9.5 8.5C9.5 7 10.7 6 12.1 6.2C13.4 6.4 14 7.3 15 7.3H17C18 7.3 18.6 6.4 19.9 6.2C21.3 6 22.5 7 22.5 8.5C22.5 10.8 21.8 11.9 21.5 14C21.2 16.2 20.9 20.5 19.3 20.5C18 20.5 18.2 17.2 16 17.2C13.8 17.2 14 20.5 12.7 20.5C11.1 20.5 10.8 16.2 10.5 14C10.2 11.9 9.5 10.8 9.5 8.5Z"
        fill="none"
        stroke="#fff"
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      <path
        d="M11.6 9.8C11.6 9 12.1 8.5 12.9 8.4"
        fill="none"
        stroke="#fff"
        strokeWidth="1.2"
        strokeLinecap="round"
        opacity="0.55"
      />
      <circle cx="22.6" cy="22.6" r="3.3" fill={`url(#${gid}-pearl)`} />
      <circle cx="21.6" cy="21.6" r="1" fill="#fff" opacity="0.95" />
    </svg>
  );
}

export function AuthFrame({
  title,
  eyebrow,
  children,
}: {
  title: string;
  eyebrow: string;
  children: ReactNode;
}) {
  const { t } = useLang();
  const reduceMotion = useReducedMotion();
  const year = new Date().getFullYear();
  const highlights = [
    { label: t.authTick1, desc: t.authTick1Desc },
    { label: t.authTick2, desc: t.authTick2Desc },
    { label: t.authTick3, desc: t.authTick3Desc },
  ];
  const rise = (delay: number) =>
    reduceMotion
      ? {}
      : {
          initial: { opacity: 0, y: 16 },
          animate: { opacity: 1, y: 0 },
          transition: { duration: 0.55, delay, ease: [0.22, 1, 0.36, 1] as const },
        };

  return (
    <div className="relative min-h-dvh overflow-hidden bg-[#040b14] text-[var(--auth-stage-ink)]">
      {/* Full-bleed studio field: CSS pools, the baked ribbon SVG, grid, grain
          and vignette. Mirrored as one layer in RTL so the light pool stays
          behind the specimen and the copy stays on the start side. */}
      <div aria-hidden className="auth-cinema pointer-events-none absolute inset-0 rtl:-scale-x-100">
        <img
          src="/auth/stage-art.svg"
          alt=""
          className="absolute inset-0 h-full w-full object-cover"
          decoding="async"
        />
        <div className="auth-cinema__grid absolute inset-0" />
        <div className="auth-cinema__grain absolute inset-0" />
        <div className="auth-cinema__vignette absolute inset-0" />
      </div>

      {/* Mobile specimen band. The sheet overlaps it with a rounded top. */}
      <div aria-hidden className="relative h-[11rem] overflow-hidden lg:hidden [@media(max-height:720px)]:h-[9rem] [@media(max-height:620px)]:hidden">
        <div className="absolute inset-0 grid place-items-center pb-5 pt-2 [@media(max-height:720px)]:pb-4 [@media(max-height:720px)]:pt-0">
          <figure className="relative m-0 h-[8.5rem] w-[5.7rem] [@media(max-height:720px)]:h-[7rem] [@media(max-height:720px)]:w-[4.7rem]">
            <div
              aria-hidden
              className="absolute inset-[-38%] rounded-[50%] bg-[radial-gradient(closest-side,rgb(159_217_255/0.22),transparent_70%)]"
            />
            <img
              src="/auth/tooth-molar.svg"
              alt=""
              data-testid="login-stage-illustration"
              className="relative h-full w-full object-contain"
              decoding="async"
            />
            <img
              src="/auth/tooth-ribbon.svg"
              alt=""
              className="pointer-events-none absolute left-1/2 top-[56%] w-[150%] -translate-x-1/2 -translate-y-1/2"
              decoding="async"
            />
          </figure>
        </div>
        <div className="pointer-events-none absolute inset-x-0 bottom-0 h-14 bg-gradient-to-b from-transparent to-[#040b14]" />
      </div>

      <div className="relative mx-auto grid w-full max-w-[110rem] lg:min-h-dvh lg:grid-cols-[minmax(0,1fr)_30rem]">
        {/* Stage: decorative, no actions, no heading semantics. */}
        <section
          aria-hidden
          className="relative hidden min-h-dvh flex-col px-10 py-10 lg:flex lg:h-dvh xl:px-14"
        >
          <motion.header {...rise(0.02)} className="relative flex items-center gap-3.5">
            <BrandGlyph size={42} tone="light" />
            <span className="flex min-w-0 flex-col">
              <strong className="text-[1.15rem] font-bold leading-tight text-white">
                {t.appName}
              </strong>
              <span className="mt-1 text-[0.66rem] font-semibold uppercase tracking-[0.16em] text-[var(--auth-stage-body)]">
                {t.workspace}
              </span>
            </span>
          </motion.header>

          {/* Specimen: the tooth and its crossed ribbon are separate images, so
              the ribbon can hide the cervical seam without re-rendering it. */}
          <motion.div {...rise(0.1)} className="relative flex min-h-[160px] flex-1 basis-0 items-center justify-center">
            <div className="relative flex h-full max-h-[500px] aspect-[390/585] items-center justify-center">
              <div
                aria-hidden
                className="absolute left-1/2 top-1/2 h-[62%] w-[165%] -translate-x-1/2 -translate-y-1/2 -rotate-[18deg] rounded-[50%] border border-[rgb(148_197_255/0.10)]"
              />
              <div
                aria-hidden
                className="absolute left-1/2 top-1/2 h-[76%] w-[196%] -translate-x-1/2 -translate-y-1/2 -rotate-[18deg] rounded-[50%] border border-dashed border-[rgb(148_197_255/0.06)]"
              />
              <div
                aria-hidden
                className="absolute left-1/2 top-1/2 h-[112%] w-[150%] -translate-x-1/2 -translate-y-1/2 rounded-[50%] bg-[radial-gradient(closest-side,rgb(159_217_255/0.16),transparent_72%)]"
              />
              <figure className="relative m-0 h-full w-full">
                <div className="auth-tooth-float relative h-full w-full">
                  <img
                    src="/auth/tooth-molar.svg"
                    alt=""
                    data-testid="login-stage-illustration"
                    className="h-full w-full object-contain"
                    decoding="async"
                  />
                </div>
                <img
                  src="/auth/tooth-ribbon.svg"
                  alt=""
                  className="pointer-events-none absolute left-1/2 top-[56%] w-[128%] -translate-x-1/2 -translate-y-1/2"
                  decoding="async"
                />
                <div
                  aria-hidden
                  className="absolute -bottom-2 left-1/2 h-8 w-[62%] -translate-x-1/2 rounded-[50%] bg-[radial-gradient(closest-side,rgb(1_4_9/0.55),transparent)]"
                />
              </figure>
            </div>
            <p className="absolute bottom-0 end-0 hidden text-[0.62rem] font-medium text-[var(--auth-stage-body)]/70 xl:block">
              {t.authSpecimenNote}
            </p>
          </motion.div>

          <motion.div {...rise(0.18)} className="relative max-w-[44rem]">
            <p className="flex items-center gap-3 text-[0.68rem] font-bold uppercase text-[var(--auth-teal)]">
              <span aria-hidden className="h-px w-7 bg-[var(--auth-teal)]/70" />
              {t.authKicker}
            </p>
            <p className="auth-headline font-display mt-3 max-w-[22ch] text-balance text-start text-[clamp(2.15rem,3.4vw,3.7rem)] font-bold text-white [text-shadow:0_2px_24px_rgb(2_7_13/0.5)]">
              {t.authHeadline}
            </p>
            <p className="mt-3 max-w-[56ch] text-pretty text-start text-[0.93rem] leading-[1.8] text-[var(--auth-stage-body)]">
              {t.authSub}
            </p>
            <ul className="mt-5 grid grid-cols-3 gap-x-6 gap-y-3 border-t border-[var(--auth-stage-line)] pt-4">
              {highlights.map((item, index) => (
                <li key={item.label} className="min-w-0">
                  <div className="flex items-baseline gap-2">
                    <span
                      dir="ltr"
                      className="tnum font-mono text-[0.6rem] font-semibold text-[var(--auth-teal)]"
                    >
                      {String(index + 1).padStart(2, '0')}
                    </span>
                    <span className="text-[0.76rem] font-semibold leading-snug text-[var(--auth-stage-ink)]">
                      {item.label}
                    </span>
                  </div>
                  <p className="mt-1 hidden text-[0.68rem] leading-[1.55] text-[var(--auth-stage-body)] 2xl:block">
                    {item.desc}
                  </p>
                </li>
              ))}
            </ul>
          </motion.div>

          <motion.footer
            {...rise(0.24)}
            className="relative mt-4 flex flex-wrap items-end justify-between gap-4 border-t border-[var(--auth-stage-line)] pt-4"
          >
            <p className="flex max-w-[38ch] items-start gap-2.5 text-[0.72rem] leading-[1.7] text-[var(--auth-stage-body)]">
              <ShieldCheck aria-hidden className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[var(--auth-teal)]" />
              <span>{t.authSecure}</span>
            </p>
            <span dir="auto" className="font-mono text-[0.62rem] text-[var(--auth-stage-body)]/80">
              © {year} {t.appName}
            </span>
          </motion.footer>
        </section>

        {/* Work sheet: porcelain in every theme, fully app-themed inside. */}
        <div className="relative -mt-6 lg:mt-0 lg:flex lg:min-h-dvh lg:flex-col lg:justify-center lg:px-6 lg:py-4 [@media(max-height:620px)]:mt-0">
          <motion.div
            {...rise(0.06)}
            className="auth-sheet flex min-h-[calc(100dvh-9.5rem)] flex-col overflow-hidden rounded-t-[1.75rem] bg-[var(--bg)] text-[var(--ink)] shadow-[0_-18px_60px_-24px_rgb(0_0_0/0.7)] lg:min-h-0 lg:rounded-[1.5rem] lg:border lg:border-white/60 lg:shadow-[0_40px_120px_-40px_rgb(0_0_0/0.85),0_0_70px_-24px_rgb(94_234_212/0.18)] [@media(max-height:620px)]:min-h-dvh [@media(max-height:620px)]:rounded-t-none"
          >
            <span aria-hidden className="auth-sheet-seam pointer-events-none absolute inset-x-10 top-0 h-px" />
            <header className="flex items-center justify-between gap-3 border-b border-[var(--border)] px-5 py-3.5 sm:px-8 lg:px-9 lg:py-4">
              <Link
                to="/welcome"
                aria-label={t.appName}
                className="flex min-h-[44px] min-w-0 items-center gap-2.5 rounded-[var(--r-md)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2"
              >
                <BrandGlyph size={32} />
                <span className="font-display truncate text-[0.98rem] font-bold text-[var(--ink)]">
                  {t.appName}
                </span>
              </Link>
              <LanguageSelect compact />
            </header>

            <main className="flex flex-1 flex-col px-5 pb-8 pt-7 sm:px-8 lg:justify-center lg:px-9 lg:pb-10 lg:pt-6">
              <div className="mx-auto w-full max-w-[24rem]">
                <p className="flex items-center gap-2 text-[0.74rem] font-semibold text-[var(--ink-2)]">
                  <span aria-hidden className="h-1.5 w-1.5 rounded-full bg-[var(--accent-2)]" />
                  {eyebrow}
                </p>
                <h1 className="font-display mt-2.5 text-[1.8rem] font-bold leading-[1.18] text-[var(--ink)] sm:text-[2rem]">
                  {title}
                </h1>
                <div className="mt-7">{children}</div>
              </div>
            </main>

            <footer className="flex items-center justify-center gap-2 border-t border-[var(--border)] px-5 py-4 text-center text-[0.7rem] leading-[1.6] text-[var(--ink-3)] lg:hidden">
              <ShieldCheck aria-hidden className="h-3.5 w-3.5 shrink-0" />
              <span className="max-w-[38ch]">{t.authSecure}</span>
            </footer>
          </motion.div>
        </div>
      </div>
    </div>
  );
}
