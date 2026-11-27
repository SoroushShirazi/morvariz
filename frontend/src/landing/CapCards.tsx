// Capability deck: the ten catalogue groups as premium 3D cards.
//
// Follows the landing 3D contract in index.css ("LANDING SECOND PASS"): the
// `li.m-3d` is the perspective stage, motion/react owns the interactive tilt
// and the scroll entrance on the plane, CSS owns the static context + glare.
// Tilt runs only on fine pointers without reduced-motion; touch and
// reduced-motion users get the same content statically. Everything is
// transform/opacity — no layout, no scroll listeners. The tilt mirrors in RTL
// so the card leans toward the pointer in both directions.

import { useRef } from 'react';
import { motion, useMotionValue, useReducedMotion, useSpring, useTransform } from 'motion/react';
import { useLang } from '../i18n/lang';
import { SectionMotif } from './SectionMotif';

const MOTIFS = ['layers', 'orbit', 'stack', 'grid', 'cascade'] as const;

function CapCard({
  title,
  items,
  index,
}: {
  title: string;
  items: string[];
  index: number;
}) {
  const { dir } = useLang();
  const reduceMotion = useReducedMotion();
  const planeRef = useRef<HTMLElement | null>(null);
  const px = useMotionValue(0.5);
  const py = useMotionValue(0.5);
  const mirror = dir === 'rtl' ? -1 : 1;
  const rotateX = useSpring(useTransform(py, [0, 1], [7, -7]), {
    stiffness: 180,
    damping: 20,
  });
  const rotateY = useSpring(
    useTransform(px, (v) => mirror * (-7 + v * 14)),
    { stiffness: 180, damping: 20 },
  );

  function onPointerMove(event: React.PointerEvent) {
    if (reduceMotion) return;
    if (typeof window !== 'undefined' && !window.matchMedia('(hover: hover) and (pointer: fine)').matches) return;
    const rect = planeRef.current?.getBoundingClientRect();
    if (!rect || rect.width === 0 || rect.height === 0) return;
    px.set((event.clientX - rect.left) / rect.width);
    py.set((event.clientY - rect.top) / rect.height);
  }

  function onPointerLeave() {
    px.set(0.5);
    py.set(0.5);
  }

  return (
    <li className="m-3d relative min-w-0">
      <span aria-hidden className="m-card-floor" />
      <motion.article
        ref={planeRef}
        onPointerMove={onPointerMove}
        onPointerLeave={onPointerLeave}
        initial={reduceMotion ? false : { opacity: 0, y: 30 }}
        whileInView={{ opacity: 1, y: 0 }}
        viewport={{ once: true, margin: '-8% 0px -8% 0px' }}
        transition={{ duration: 0.55, delay: (index % 2) * 0.08, ease: [0.22, 1, 0.36, 1] }}
        whileHover={reduceMotion ? undefined : { y: -5 }}
        style={
          reduceMotion
            ? undefined
            : { rotateX, rotateY, transformStyle: 'preserve-3d' }
        }
        className="m-will-transform m-3d-plane m-origin-center relative flex h-full min-w-0 flex-col overflow-hidden rounded-[1.25rem] border border-[var(--m-line)] bg-[var(--m-paper)] p-6 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-300 ease-out hover:border-[var(--m-teal)] hover:shadow-[0_36px_80px_-32px_rgb(4_38_46/0.35)] sm:p-7"
      >
        <div className="flex items-start justify-between gap-3">
          <span dir="ltr" className="tnum text-[0.72rem] font-bold tracking-[0.14em] text-[var(--m-teal-deep)]">
            {String(index + 1).padStart(2, '0')}
          </span>
          <SectionMotif variant={MOTIFS[index % MOTIFS.length]} />
        </div>
        <h3 className="m-display mt-4 text-[1.12rem] font-extrabold leading-8 text-[var(--m-ink)]">
          {title}
        </h3>
        <ul className="mt-3 flex flex-col gap-1.5">
          {items.map((item) => (
            <li
              key={item}
              className="flex items-start gap-2 text-[0.88rem] leading-7 text-[var(--m-body)]"
            >
              <span
                aria-hidden
                className="mt-[0.7rem] inline-block h-1.5 w-1.5 shrink-0 rounded-full bg-[var(--m-teal)]"
              />
              {item}
            </li>
          ))}
        </ul>
        <span aria-hidden className="m-glare" />
      </motion.article>
    </li>
  );
}

export function CapabilityCards({
  groups,
}: {
  groups: { title: string; items: string[] }[];
}) {
  return (
    <ul className="grid min-w-0 gap-4 sm:grid-cols-2">
      {groups.map((group, index) => (
        <CapCard key={group.title} title={group.title} items={group.items} index={index} />
      ))}
    </ul>
  );
}
