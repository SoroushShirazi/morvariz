// Module 06: shared presentational primitives for the workforce workspace.

import type { ReactNode } from 'react';
import { ApiError } from '../../api/client';
import { ErrorBox, Pill, type PillTone } from '../ui';
import { useLang } from '../../i18n/lang';
import { statusLabel, statusToneOf } from './workforceUi';

export function StatusPill({ code, tone }: { code: string | null | undefined; tone?: PillTone }) {
  const { t } = useLang();
  if (!code) return null;
  const resolved = tone ?? statusToneOf(code);
  return (
    <Pill tone={resolved}>
      {statusLabel(t as unknown as Record<string, unknown>, code)}
    </Pill>
  );
}

export function MetricTile({ label: title, value, hint }: { label: string; value: ReactNode; hint?: ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <div className="text-[0.6875rem] font-medium leading-4 st-mute">{title}</div>
      <div className="mt-1 break-words font-display text-2xl font-bold leading-tight tnum">{value}</div>
      {hint ? <div className="mt-1 text-[0.6875rem] leading-4 st-faint">{hint}</div> : null}
    </div>
  );
}

export function FieldError({ children }: { children?: ReactNode }) {
  if (!children) return null;
  return <p role="alert" className="form-feedback" data-kind="error">{children}</p>;
}

export function InlineNotice({ children }: { children?: ReactNode }) {
  if (!children) return null;
  return (
    <div role="status" aria-live="polite" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-3 py-2 text-sm">
      {children}
    </div>
  );
}

/** Error display that keeps server validation details readable. */
export function WfError({ error }: { error: unknown }) {
  const { t } = useLang();
  if (error instanceof ApiError) {
    const detail = error.problem.detail || error.problem.title;
    const fieldErrors = error.problem.errors
      ? Object.values(error.problem.errors).flat().filter(Boolean)
      : [];
    return (
      <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm st-err">
        <p className="font-semibold">{t.errUnexpected}</p>
        {detail ? <p className="mt-1 break-words text-xs leading-5" dir="auto">{detail}</p> : null}
        {fieldErrors.length > 0 ? (
          <ul className="mt-1 list-disc ps-5 text-xs leading-5">
            {fieldErrors.map((msg, i) => <li key={i} className="break-words" dir="auto">{msg}</li>)}
          </ul>
        ) : null}
      </div>
    );
  }
  return <ErrorBox error={error} />;
}

export function SubHeading({ children }: { children: ReactNode }) {
  return <h3 className="mb-1.5 text-xs font-bold st-mute">{children}</h3>;
}

export function PagerBar({
  page, pages, onPrev, onNext,
}: { page: number; pages: number; onPrev: () => void; onNext: () => void }) {
  const { t } = useLang();
  return (
    <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
      <span className="text-xs st-mute tnum">
        {t.wf_pageInfo.replace('{page}', String(page)).replace('{pages}', String(pages))}
      </span>
      <div className="flex items-center gap-2">
        <button
          type="button"
          onClick={onPrev}
          disabled={page <= 1}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          {t.wf_prev}
        </button>
        <button
          type="button"
          onClick={onNext}
          disabled={page >= pages}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          {t.wf_next}
        </button>
      </div>
    </div>
  );
}
