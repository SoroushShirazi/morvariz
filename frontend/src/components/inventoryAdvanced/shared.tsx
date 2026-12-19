// Shared presentation helpers for the Module 10 advanced inventory workspace.
// All quantity/value display goes through the locale formatters; stable server
// enums are mapped to dictionary labels (never shown as raw keys).

import type { ReactNode } from 'react';
import { useLang, type Lang } from '../../i18n/lang';
import type { Dict } from '../../i18n/strings';
import { formatDateOnly, formatDateTime, formatMoney } from '../../i18n/format';
import { ErrorBox, MutationStatus, Pill, type PillTone } from '../ui';
import { useApi } from '../useApi';
import type { PageResult, Warehouse } from './types';

export interface ItemLite {
  itemId: string; sku: string; name: string; category: string; unit: string;
  isActive: boolean; trackingMode?: string; itemStatus?: string;
  requiresExpiry?: boolean; requiresInspection?: boolean; reorderThreshold?: number | null;
}
export interface LocationLite {
  locationId: string; name: string; isActive: boolean; code?: string | null;
  locationType?: string; isQuarantine?: boolean;
}
export interface MemberLite {
  membershipId: string; userId?: string; userName?: string; displayName?: string;
  email?: string; roleName?: string;
}
export interface CaseLite { caseId: string; caseNumber: string; status?: string }

export function humanize(value: string): string {
  return value.replace(/_/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/^./, (c) => c.toUpperCase());
}

export function num(value?: number | null, lang = 'en', digits = 4): string {
  if (value === null || value === undefined) return '—';
  const locale = lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar-SA' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US';
  try { return new Intl.NumberFormat(locale, { maximumFractionDigits: digits }).format(value); }
  catch { return String(value); }
}

export function qty(value: number | null | undefined, unit: string, lang: string): string {
  return `${num(value, lang)} ${unit}`.trim();
}

export function money(value: number | null | undefined, currency: string | null | undefined, lang: Lang): string {
  return formatMoney(value, currency, lang);
}

export function dateText(value?: string | null, lang: Lang = 'en'): string {
  if (!value) return '—';
  return formatDateOnly(value, lang);
}

export function dateTimeText(value?: string | null, lang: Lang = 'en'): string {
  if (!value) return '—';
  return formatDateTime(value, lang);
}

function tkey(t: Dict, key: string): string | null {
  const value = (t as unknown as Record<string, string>)[key];
  return value && value.length > 0 ? value : null;
}

export function statusLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_status_${code}`) ?? humanize(code);
}

export function movementLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_mov_${code}`) ?? humanize(code);
}

export function policyLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_policy_${code}`) ?? humanize(code);
}

export function valuationPolicyLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_val_${code}`) ?? humanize(code);
}

export function classificationLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_class_${code}`) ?? humanize(code);
}

export function returnPolicyLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_return_${code}`) ?? humanize(code);
}

export function sourceLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_src_${code}`) ?? humanize(code);
}

export function severityLabel(t: Dict, code?: string | null): string {
  if (!code) return '—';
  return tkey(t, `ai_sev_${code}`) ?? humanize(code);
}

export function toneFor(code?: string | null): PillTone {
  if (!code) return 'mute';
  if (/^(Accepted|Approved|Posted|Received|Closed|Resolved|Passed|Active|Complete|Normal|Fulfilled|Confirmed|Released|Allocated)$/i.test(code)) return 'ok';
  if (/^(Rejected|Failed|Recalled|Disposed|Expired|Error|Critical|Unavailable|OutOfRange|Discrepancy|Cancelled)$/i.test(code)) return 'err';
  if (/^(AwaitingInspection|PartiallyAccepted|PartiallyReceived|PartiallyRejected|Requested|Open|Quarantined|Warning|UnderReview|PendingAllocation|PartiallyAllocated|PartiallyTraceable|MissingSourceReference|LegacyData)$/i.test(code)) return 'warn';
  if (/^(InTransit|Receiving|Contained|Reviewed|Issued|Draft|Consumed)$/i.test(code)) return 'info';
  return 'mute';
}

export function StatusPill({ code }: { code?: string | null }) {
  const { t } = useLang();
  if (!code) return null;
  return <Pill tone={toneFor(code)}>{statusLabel(t, code)}</Pill>;
}

export function SummaryCard({ label, value, hint, tone }: {
  label: string; value: ReactNode; hint?: ReactNode; tone?: 'ok' | 'warn' | 'err' | 'info';
}) {
  const toneCls = tone === 'err' ? 'text-[var(--err)]' : tone === 'warn' ? 'text-[var(--warn)]'
    : tone === 'ok' ? 'text-[var(--ok)]' : tone === 'info' ? 'text-[var(--info)]' : '';
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="break-words text-xs st-mute">{label}</div>
      <div className={`tnum mt-1 break-words text-lg font-bold ${toneCls}`}>{value}</div>
      {hint ? <div className="mt-1 break-words text-xs st-faint">{hint}</div> : null}
    </div>
  );
}

export function CheckField({ label, checked, onChange, disabled }: {
  label: string; checked: boolean; onChange: (v: boolean) => void; disabled?: boolean;
}) {
  return (
    <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
      <input type="checkbox" className="h-5 w-5 shrink-0 accent-[var(--accent)]" checked={checked}
        onChange={(e) => onChange(e.target.checked)} disabled={disabled} />
      <span className="min-w-0 break-words">{label}</span>
    </label>
  );
}

export function MutationFeedback({ mutation, message }: {
  mutation: { error: unknown; status: 'idle' | 'pending' | 'success' | 'error' };
  message?: string;
}) {
  return (
    <>
      <MutationStatus status={mutation.status} message={message} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
    </>
  );
}

const TH = 'border-b border-[var(--border)] px-2 py-2 text-start font-semibold st-mute whitespace-nowrap';
const TD = 'border-b border-[var(--border)] px-2 py-2 align-top break-words';

export function ScopeTable({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div role="region" aria-label={label} tabIndex={0}
      className="min-w-0 overflow-x-auto rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
      <table className="w-full min-w-[36rem] border-collapse text-start text-xs">{children}</table>
    </div>
  );
}

export { TH, TD };

export function useItems(orgId: string) {
  return useApi<PageResult<ItemLite>>(`/orgs/${orgId}/inventory/items?page=1&pageSize=200`);
}

export function useLocations(orgId: string) {
  return useApi<LocationLite[]>(`/orgs/${orgId}/inventory-center/locations/tree`);
}

export function useWarehouses(orgId: string) {
  return useApi<Warehouse[]>(`/orgs/${orgId}/inventory-ops/warehouses`);
}

export function useMembers(orgId: string, enabled: boolean) {
  return useApi<MemberLite[] | { items?: MemberLite[] }>(enabled ? `/orgs/${orgId}/members` : null);
}

export function memberRows(data: MemberLite[] | { items?: MemberLite[] } | null | undefined): MemberLite[] {
  if (!data) return [];
  return Array.isArray(data) ? data : (data.items ?? []);
}

export function memberName(m: MemberLite): string {
  return m.displayName || m.userName || m.email || m.membershipId.slice(0, 8);
}

export function itemLabel(item: ItemLite): string {
  return `${item.sku} · ${item.name}`;
}

export function locationLabel(l: LocationLite): string {
  return `${l.name}${l.isQuarantine ? ' (Q)' : ''}`;
}

export function errText(error: unknown): string {
  if (error instanceof Error) return error.message;
  return String(error);
}
