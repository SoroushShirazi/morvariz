// Module 05: shared presentational primitives for the planning workspace.

import type { ReactNode } from 'react';
import { ApiError } from '../../api/client';
import { ErrorBox, Pill } from '../ui';
import { useLang } from '../../i18n/lang';
import { formatMinutes, runStatusKey, runStatusTone, severityTone } from './optimizationUi';

export function label(t: Record<string, unknown>, key: string, fallback?: string): string {
  const value = t[key];
  return typeof value === 'string' && value.length > 0 ? value : (fallback ?? key);
}

export function RunStatusPill({ status }: { status: string }) {
  const { t } = useLang();
  return (
    <Pill tone={runStatusTone(status)}>
      {label(t as unknown as Record<string, unknown>, runStatusKey(status), status)}
    </Pill>
  );
}

export function SeverityPill({ severity }: { severity: string }) {
  const { t } = useLang();
  const key = `po_sev_${severity.toLowerCase()}`;
  const dict = t as unknown as Record<string, unknown>;
  const text = typeof dict[key] === 'string' ? dict[key] as string : severity;
  return <Pill tone={severityTone(severity)}>{text}</Pill>;
}

export function DurationText({ minutes }: { minutes: number }) {
  const { t } = useLang();
  return <span className="tnum">{formatMinutes(minutes, t.po_minUnit)}</span>;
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

export function UtilBar({ percent, name }: { percent?: number | null; name: string }) {
  const value = Math.max(0, Math.round(percent ?? 0));
  const over = value > 100;
  const width = Math.min(100, value);
  return (
    <div className="min-w-0">
      <div
        role="progressbar"
        aria-label={name}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={Math.min(100, value)}
        className="h-2 w-full overflow-hidden rounded-full bg-[var(--bg)]"
      >
        <div
          className={`h-full rounded-full ${over ? 'bg-[var(--err)]' : 'bg-[var(--accent)]'}`}
          style={{ width: `${width}%` }}
        />
      </div>
      <div className={`mt-1 text-[0.6875rem] tnum ${over ? 'text-[var(--err)]' : 'st-mute'}`}>
        {value}%
      </div>
    </div>
  );
}

export function FieldError({ children }: { children: ReactNode }) {
  if (!children) return null;
  return <p role="alert" className="form-feedback" data-kind="error">{children}</p>;
}

export function InlineNotice({ children }: { children: ReactNode }) {
  if (!children) return null;
  return (
    <div role="status" aria-live="polite" className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-3 py-2 text-sm">
      {children}
    </div>
  );
}

/** Scheduling conflicts carry actionable, server-authored constraint details
 * (which workcell, technician, skill or stale input failed). The shared
 * ErrorBox intentionally hides backend prose, so these stable conflict codes
 * surface a localized heading plus the authored constraint sentence. */
const CONFLICT_CODES = new Set([
  'proposal.manual-conflict', 'proposal.stale', 'proposal.invalid', 'production.publish-conflict',
]);

export function OperationError({ error, publish = false }: { error: unknown; publish?: boolean }) {
  const { t } = useLang();
  if (error instanceof ApiError && CONFLICT_CODES.has(error.problem.code)) {
    return (
      <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm st-err">
        <p className="font-medium">{publish ? t.po_publishRejected : t.po_manualRejected}</p>
        <p className="mt-1 text-xs leading-5" dir="auto">{error.problem.detail}</p>
      </div>
    );
  }
  return <ErrorBox error={error} />;
}
