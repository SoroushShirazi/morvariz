// MP05 tour controller: shell-level guided-tour panel. State lives in the
// user-scoped academy pref (tourId + step survive navigation, refresh and
// org switches since entries are explicit); validation is the live address
// bar matching the step's real route. No spotlight geometry is faked: the
// panel names the target route and only advances on a real match.
import { useState } from 'react';
import { Link, useLocation } from 'react-router';
import { useLang } from '../i18n/lang';
import { notifyPrefsUserChanged, usePrefsUser } from '../theme/prefs';
import { Button, SecondaryButton } from './ui';
import { FIRST_STEPS_TOUR, completeLesson, endTour, readTour, tourGoto } from './academyLearn';

export function TourPanel({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const location = useLocation();
  const [, setTick] = useState(0);
  usePrefsUser(() => setTick((n) => n + 1));
  const tour = readTour();
  if (!tour) return null;
  if (tour.tourId !== 'first-steps') return null;
  const ix = Math.min(tour.ix, FIRST_STEPS_TOUR.length - 1);
  const step = FIRST_STEPS_TOUR[ix];
  const here =
    location.pathname.endsWith(step.route) ||
    (step.route === '/academy' && location.pathname.includes('/academy'));
  const last = ix >= FIRST_STEPS_TOUR.length - 1;

  function refresh() {
    notifyPrefsUserChanged();
    setTick((n) => n + 1);
  }

  return (
    <div
      data-tour-panel
      role="region"
      aria-label={t.learnStartTour}
      className="fixed inset-x-3 bottom-[calc(4.75rem+env(safe-area-inset-bottom))] z-50 mx-auto max-w-xl rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--surface)] p-4 shadow-[var(--shadow-2)] sm:inset-x-auto sm:bottom-6 sm:end-6 sm:w-[26rem]"
    >
      <p className="text-xs font-bold uppercase tracking-wide st-mute">{t.learnStartTour} · <span className="tnum" dir="ltr">{ix + 1}/{FIRST_STEPS_TOUR.length}</span></p>
      <p className="mt-1 text-sm font-bold">{t[step.titleKey as keyof typeof t] as string}</p>
      <p className="mt-0.5 text-sm leading-6">{step.body[lang]}</p>
      <p role="status" className="tnum mt-1 text-xs st-mute"><span dir="ltr">{step.route}</span> · {here ? t.learnVisited : t.learnNotStarted}</p>
      <div className="mt-2 flex flex-wrap gap-2">
        <Link
          to={`/org/${orgId}${step.route === '/academy' ? '/academy?tab=learn' : step.route}`}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-4 py-2 text-sm font-semibold hover:border-[var(--accent)]"
        >
          <span dir="ltr">{step.route}</span>
        </Link>
        <SecondaryButton type="button" disabled={ix === 0} onClick={() => { tourGoto(ix - 1); refresh(); }}>
          {t.learnTourBack}
        </SecondaryButton>
        <Button
          type="button"
          disabled={!here}
          onClick={() => {
            if (last) {
              completeLesson('welcome-tour');
              endTour();
            } else {
              tourGoto(ix + 1);
            }
            refresh();
          }}
        >
          {last ? t.learnMarkComplete : t.learnTourNext}
        </Button>
        <SecondaryButton type="button" onClick={() => { endTour(); refresh(); }}>
          {t.learnTourSkip}
        </SecondaryButton>
      </div>
    </div>
  );
}
