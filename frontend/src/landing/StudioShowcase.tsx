// StudioShowcase: signature review-workspace demonstration on real sample
// dentition. The live viewer keeps every test contract (presets, wireframe
// toggle, jaw isolation, tooth picking, 28-tooth stats, sample disclaimer);
// the rail explains what review includes and excludes using existing FAQ copy,
// ordered demo badge → FAQ → honest limitation so the reader ends on what is
// NOT claimed. Static by design: no scroll listener, no rail drift — the
// stage and the copy stay put and the viewer animates on its own loop.
import { ArchViewport } from './ArchViewport';
import { useLang } from '../i18n/lang';

export function StudioShowcase() {
  const { t } = useLang();

  return (
    <div className="grid gap-5 lg:grid-cols-[minmax(0,7fr)_minmax(0,5fr)] lg:gap-6">
      <div className="min-w-0 overflow-hidden rounded-[1.25rem] border border-[var(--m-night-line)] bg-[var(--m-night)] p-2 shadow-[inset_0_1px_0_rgb(255_255_255/0.05),0_32px_64px_-40px_rgb(0_0_0/0.8)] sm:p-3">
        <ArchViewport showcase />
      </div>
      <aside className="flex min-w-0 flex-col gap-3 lg:sticky lg:top-24 lg:max-h-[calc(100vh-7.5rem)] lg:self-start lg:overflow-y-auto lg:overscroll-contain lg:pe-1">
        <div className="rounded-[var(--m-radius)] border border-[var(--m-line)] border-s-4 border-s-[var(--m-teal)] bg-white p-5 shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
          <p className="flex items-center gap-2 text-[0.72rem] font-bold text-[var(--m-teal)]">
            <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--m-teal)]" />
            {t.demoBadge}
          </p>
          <h3 className="mt-1.5 text-[1.05rem] font-bold">{t.faq2Q}</h3>
          <p className="mt-1.5 text-[0.9rem] leading-7 text-[var(--m-body)]">{t.faq2A}</p>
        </div>
        <div className="rounded-[var(--m-radius)] border border-[var(--m-line)] bg-white p-5 shadow-[0_1px_2px_rgb(10_10_10/0.04)]">
          <h3 className="text-[1.05rem] font-bold">{t.out2Title}</h3>
          <p className="mt-1.5 text-[0.9rem] leading-7 text-[var(--m-body)]">{t.faq5A}</p>
        </div>
        <div className="rounded-[var(--m-radius)] border border-dashed border-[var(--m-teal-mid)] bg-[var(--m-teal-soft)]/70 p-5">
          <h3 className="text-[1.05rem] font-bold">{t.faq3Q}</h3>
          <p className="mt-1.5 text-[0.9rem] leading-7 text-[var(--m-body)]">{t.faq3A}</p>
        </div>
      </aside>
    </div>
  );
}
