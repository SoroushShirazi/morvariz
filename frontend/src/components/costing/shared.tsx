import type { ReactNode } from 'react';
import { useLang } from '../../i18n/lang';
import type { Dict } from '../../i18n/strings';
import { Pill } from '../ui';

export type Tone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';

export function humanize(value: string): string {
  return value.replace(/_/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/\b\w/g, (c) => c.toUpperCase());
}

export function loc(lang: string): string {
  return lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US';
}

export function money(value?: number | null, currency = 'USD', lang = 'en'): string {
  if (value === null || value === undefined) return '—';
  try {
    return new Intl.NumberFormat(loc(lang), { style: 'currency', currency, minimumFractionDigits: 2, maximumFractionDigits: 4 }).format(value);
  } catch {
    return `${value.toFixed(2)} ${currency}`;
  }
}

export function num(value?: number | null, lang = 'en', digits = 2): string {
  if (value === null || value === undefined) return '—';
  try { return new Intl.NumberFormat(loc(lang), { maximumFractionDigits: digits }).format(value); } catch { return String(value); }
}

export function pct(value?: number | null, lang = 'en'): string {
  if (value === null || value === undefined) return '—';
  try { return new Intl.NumberFormat(loc(lang), { maximumFractionDigits: 2, minimumFractionDigits: 0 }).format(value) + '%'; } catch { return `${value}%`; }
}

export function dateText(value?: string | null, lang = 'en'): string {
  if (!value) return '—';
  const d = new Date(value.length === 10 ? `${value}T00:00:00Z` : value);
  if (Number.isNaN(d.getTime())) return value;
  return d.toLocaleDateString(loc(lang), { year: 'numeric', month: 'short', day: 'numeric' });
}

export function dateTimeText(value?: string | null, lang = 'en'): string {
  if (!value) return '—';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return d.toLocaleString(loc(lang), { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export function dict(t: Dict, key: string, fallback?: string): string {
  const v = (t as unknown as Record<string, string>)[key];
  return v && v.length > 0 ? v : fallback ?? humanize(key.split('_').slice(-1)[0] ?? key);
}

export function label(t: Dict, prefix: string, code?: string | null): string {
  if (!code) return '—';
  const v = (t as unknown as Record<string, string>)[`costing_${prefix}_${code}`];
  return v && v.length > 0 ? v : humanize(code);
}

export function alertLabel(t: Dict, code: string): string {
  const v = (t as unknown as Record<string, string>)[`costing_alert_${code}`];
  return v && v.length > 0 ? v : humanize(code);
}

export function toneFor(code?: string | null): Tone {
  if (!code) return 'mute';
  if (/^(Approved|Published|Finalized|Verified|Healthy|Complete|Passed|Effective|Active|Paid|OnEstimate|UnderBudget)$/i.test(code)) return 'ok';
  if (/^(Rejected|Failed|Negative|NotEffective|Reversed|OverEstimate|BelowTarget|AdjustmentPending|AwaitingData)$/i.test(code)) return 'err';
  if (/^(Draft|Submitted|PendingApproval|AwaitingReview|Reopened|Provisional|PendingFinalization|BelowTargetMargin|EstimatedWithAssumptions|PartiallyEstimated|AwaitingQuality|OnHold)$/i.test(code)) return 'warn';
  if (/^(ReadyForFinalization|InProgress|Allocated|Open|InProduction|AwaitingCostFinalization|ReworkInProgress)$/i.test(code)) return 'info';
  return 'mute';
}

export function Badge({ tone, children }: { tone: Tone; children: ReactNode }) {
  return <Pill tone={tone}>{children}</Pill>;
}

export function StatusBadge({ prefix, code }: { prefix: string; code?: string | null }) {
  const { t } = useLang();
  return <Badge tone={toneFor(code)}>{label(t, prefix, code)}</Badge>;
}

export function SummaryCard({ title, value, hint }: { title: string; value: ReactNode; hint?: ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="text-xs break-words st-mute">{title}</div>
      <div className="mt-1 break-words text-lg font-bold tnum">{value}</div>
      {hint ? <div className="mt-1 break-words text-xs st-faint">{hint}</div> : null}
    </div>
  );
}

export function CheckField({ label: text, checked, onChange, disabled }: { label: string; checked: boolean; onChange: (v: boolean) => void; disabled?: boolean }) {
  return (
    <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
      <input type="checkbox" className="h-5 w-5" checked={checked} onChange={(e) => onChange(e.target.checked)} disabled={disabled} />
      <span className="break-words">{text}</span>
    </label>
  );
}

export function ScopeTable({ label: ariaLabel, children }: { label: string; children: ReactNode }) {
  return (
    <div role="region" aria-label={ariaLabel} tabIndex={0} className="min-w-0 overflow-x-auto rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
      <table className="w-full min-w-[36rem] border-collapse text-start text-xs">
        {children}
      </table>
    </div>
  );
}

export const TH = 'border-b border-[var(--border)] px-2 py-2 text-start font-semibold st-mute whitespace-nowrap';
export const TD = 'border-b border-[var(--border)] px-2 py-2 align-top break-words';
