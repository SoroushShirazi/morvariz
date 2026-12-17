// Feature 45: subscription, billing, plan changes, quotas and the platform
// operator plane. All figures and states come from the authorized API; no
// price, limit or capability is hardcoded in React, and checkout success is
// only shown after the server has processed a verified provider event.

import { useEffect, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { formatCount, formatDateTime } from '../i18n/format';
import {
  Button, ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, SegmentedControl, Select,
  Skeleton, StatusText, TableCaption, TextInput, useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

type Tab = 'subscription' | 'plans' | 'billing' | 'entitlements' | 'usage' | 'exports' | 'platform';
const BASE_TABS: Tab[] = ['subscription', 'plans', 'billing', 'entitlements', 'usage', 'exports'];

function saasTone(status: string): 'ok' | 'warn' | 'info' | 'mute' {
  switch (status) {
    case 'Active':
    case 'Trialing':
    case 'Completed':
    case 'Approved':
    case 'Ready':
    case 'Delivered':
    case 'Succeeded':
      return 'ok';
    case 'Cancelled':
    case 'CancellationPending':
    case 'Expired':
      return 'mute';
    case 'Failed':
    case 'PastDue':
    case 'Suspended':
    case 'Rejected':
      return 'warn';
    default:
      return 'info';
  }
}

function money(amount: number, currency: string, lang: string): string {
  const locale = lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar-EG' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US';
  try {
    // No fraction-digit cap: the currency's own minor unit applies (e.g. KWD/BHD use 3).
    return new Intl.NumberFormat(locale, { style: 'currency', currency }).format(amount);
  } catch {
    return `${amount.toFixed(2)} ${currency}`;
  }
}

function StatTile({ label, value, tone = 'info' }: { label: string; value: ReactNode; tone?: 'ok' | 'warn' | 'info' | 'mute' }) {
  const color = tone === 'ok' ? 'var(--ok)' : tone === 'warn' ? 'var(--warn)' : tone === 'mute' ? 'var(--ink-3)' : 'var(--accent)';
  return (
    <div className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
      <span aria-hidden className="absolute inset-y-0 start-0 w-1" style={{ background: color }} />
      <p className="truncate text-[0.68rem] font-semibold st-faint">{label}</p>
      <div className="tnum mt-1 min-w-0 truncate text-lg font-bold leading-tight" dir="ltr">{value}</div>
    </div>
  );
}

interface Price { priceId: string; planCode: string; interval: string; currency: string; amount: number; trialDays: number; graceDays: number; memberLimit?: number | null; branchLimit?: number | null; storageLimitBytes?: number | null; effectiveFromUtc: string; effectiveToUtc?: string | null; }
interface PlanEntry { code: string; displayName: string; description: string; features: string[]; prices: Price[]; }
interface Tenant { orgId: string; displayName: string; lifecycleState: string; serviceStatus: string; configRevision: number; orgStatus: string; }
interface Subscription {
  subscriptionId: string; planCode: string; status: string; revision: number; startedAtUtc: string; reason?: string | null;
  priceAmount?: number | null; currency?: string | null; billingInterval?: string | null; trialEndsAtUtc?: string | null;
  currentPeriodStartUtc?: string | null; currentPeriodEndUtc?: string | null; cancelAtPeriodEnd?: boolean;
  graceEndsAtUtc?: string | null; dunningAttempts?: number;
  memberLimit?: number | null; branchLimit?: number | null; storageLimitBytes?: number | null;
}
interface Entitlement { featureKey: string; allowed: boolean; source: string; reason: string; code?: string; }
interface Meter { meterKey: string; displayName: string; unit: string; value: number; window: string; source: string; countingRule: string; }
interface QuotaRow { meterKey: string; current: number; limit?: number | null; remaining?: number | null; status: string; }
interface Quota { subscriptionStatus: string; gateReason?: string | null; meters: QuotaRow[]; }
interface ExportManifest { exportId: string; scope: string; format: string; status: string; createdAtUtc: string; resultSummary?: string | null; }
interface Checkout { checkoutId: string; planCode: string; interval: string; currency: string; amount: number; status: string; provider: string; simulated: boolean; createdAtUtc: string; completedAtUtc?: string | null; failureReason?: string | null; }
interface Payment { paymentId: string; kind: string; amount: number; currency: string; status: string; provider: string; providerPaymentId?: string | null; occurredAtUtc: string; }
interface Billing { subscription?: Subscription | null; checkouts: Checkout[]; payments: Payment[]; providerConfigured: boolean; sandboxCompletionAvailable: boolean; }
interface PlanChange { requestId: string; orgId: string; displayName?: string | null; fromPlanCode: string; toPlanCode: string; effectiveMode: string; status: string; reason: string; requestedAtUtc: string; decidedAtUtc?: string | null; decisionNote?: string | null; appliedRevision?: number | null; }
interface CurrencyAmount { currency: string; amount: number; }
interface Revenue { contractedMonthly: CurrencyAmount[]; collected: CurrencyAmount[]; activeSubscriptions: number; trialing: number; pastDue: number; cancelledOrExpired: number; basis: string; note: string; }
interface PlatformAccess { isPlatformAdmin: boolean; reason: string; email?: string | null; }
interface TenantRow { orgId: string; displayName: string; lifecycleState: string; serviceStatus: string; planCode?: string | null; subscriptionStatus?: string | null; priceAmount?: number | null; currency?: string | null; interval?: string | null; currentPeriodEndUtc?: string | null; revision: number; }
interface PlatformOverview { tenants: TenantRow[]; revenue: Revenue; pendingPlanChanges: number; recentBillingEvents: number; note: string; }
interface BillingEvent { providerEventId: string; eventType: string; status: string; receivedAtUtc: string; error?: string | null; }

export function SaasPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const access = useApi<PlatformAccess>('/platform/saas/access');
  const tabs: Tab[] = access.data?.isPlatformAdmin ? [...BASE_TABS, 'platform'] : BASE_TABS;
  const paramTab = params.get('tab') as Tab | null;
  const [tab, setTab] = useState<Tab>(paramTab && tabs.includes(paramTab) ? paramTab : 'subscription');
  useEffect(() => {
    if (paramTab && tabs.includes(paramTab) && paramTab !== tab) setTab(paramTab);
  }, [paramTab, tab, tabs]);
  function selectTab(next: Tab) {
    setTab(next);
    setParams(next === 'subscription' ? new URLSearchParams() : new URLSearchParams({ tab: next }), { replace: true });
  }
  return (
    <Page title={t.subscription} eyebrow={t.sa_eyebrow} description={t.sa_pageHint}>
      <div className="mb-4 overflow-x-auto rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-2 shadow-[var(--shadow-1)]">
        <SegmentedControl
          label={t.subscription}
          value={tab}
          onChange={selectTab}
          options={tabs.map((k) => ({ value: k, label: t[`sa_${k}` as keyof typeof t] as string }))}
        />
      </div>
      {tab === 'subscription' ? <SubscriptionTab orgId={orgId ?? ''} /> : null}
      {tab === 'plans' ? <PlansTab orgId={orgId ?? ''} /> : null}
      {tab === 'billing' ? <BillingTab orgId={orgId ?? ''} /> : null}
      {tab === 'entitlements' ? <EntitlementsTab orgId={orgId ?? ''} /> : null}
      {tab === 'usage' ? <UsageTab orgId={orgId ?? ''} /> : null}
      {tab === 'exports' ? <ExportsTab orgId={orgId ?? ''} /> : null}
      {tab === 'platform' && access.data?.isPlatformAdmin ? <PlatformTab /> : null}
    </Page>
  );
}

/** A missing tenant/subscription is a normal pre-provisioning state, not a
 *  transport failure: the API answers 404 for absent subresources, so those
 *  responses render an empty state while every other status stays an error. */
function isMissing(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 404;
}

/** A 403 from a SaaS endpoint is a permission denial, never a generic fetch
 *  failure. Callers render the denied copy inside an Empty instead of an
 *  ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

function SubscriptionTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const tenant = useApi<Tenant>(`/orgs/${orgId}/saas/tenant`);
  // Dependent reads wait for the tenant: an unprovisioned org is a normal
  // pre-sales state, and firing four subresource calls would spray 404s into
  // the console for a page that only shows the provisioning empty state.
  // Gate on a resolved tenant too: while the tenant read is still in flight
  // (or failed), `data` is null and the subresources must not fire.
  const tenantReady = !tenant.loading && !tenant.error && tenant.data !== null;
  const current = useApi<Subscription>(tenantReady ? `/orgs/${orgId}/saas/subscription/current` : null);
  const history = useApi<Subscription[]>(tenantReady ? `/orgs/${orgId}/saas/subscriptions` : null);
  const changes = useApi<PlanChange[]>(tenantReady ? `/orgs/${orgId}/saas/plan-change-requests` : null);
  const revenue = useApi<Revenue>(tenantReady ? `/orgs/${orgId}/saas/revenue` : null);
  const mutation = useMutation();
  const [notice, setNotice] = useState('');
  const [cancelOpen, setCancelOpen] = useState(false);
  const [cancelMode, setCancelMode] = useState<'periodEnd' | 'immediate'>('periodEnd');

  async function provision(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() => api(`/orgs/${orgId}/saas/tenant/provision`, { method: 'POST', body: JSON.stringify({ displayName: null }) }));
    tenant.refresh(); current.refresh(); history.refresh();
  }
  async function cancel(immediate: boolean) {
    setNotice('');
    const ok = await mutation.run(() => api(`/orgs/${orgId}/saas/cancel`, {
      method: 'POST', body: JSON.stringify({ immediate, reason: immediate ? 'immediate cancellation' : 'cancel at period end' }),
    }), () => { current.refresh(); history.refresh(); });
    if (ok) { setNotice(t.sa_cancelNote); setCancelOpen(false); }
  }
  async function resume() {
    setNotice('');
    await mutation.run(() => api(`/orgs/${orgId}/saas/resume`, { method: 'POST', body: '{}' }),
      () => { current.refresh(); history.refresh(); });
  }
  async function cancelRequest(requestId: string) {
    await mutation.run(() => api(`/orgs/${orgId}/saas/plan-change-requests/${requestId}/cancel`, { method: 'POST', body: '{}' }), changes.refresh);
  }

  if (tenant.loading && !tenant.data) return <Skeleton lines={4} />;
  if (isMissing(tenant.error) && !tenant.data) {
    return (
      <Section title={t.sa_subscription}>
        <Empty title={t.sa_subscription}>{t.sa_notProvisioned}</Empty>
        <form onSubmit={provision} className="mt-3">
          <Button type="submit" disabled={mutation.busy}>{t.sa_provision}</Button>
        </form>
        {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      </Section>
    );
  }
  if (tenant.error && !tenant.data) {
    return (
      <Section title={t.sa_subscription}>
        <ErrorBox error={tenant.error} onRetry={tenant.refresh} />
        <form onSubmit={provision} className="mt-2"><Button type="submit" disabled={mutation.busy}>{t.sa_provision}</Button></form>
      </Section>
    );
  }
  const sub = current.data;
  return (
    <Section title={t.sa_subscription} hint={tenant.data ? (<span>{tenant.data.lifecycleState} · {t.sa_revision} <span className="tnum" dir="ltr">{formatCount(tenant.data.configRevision, lang)}</span></span>) : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {current.error && !isMissing(current.error) ? <div className="mb-2"><ErrorBox error={current.error} onRetry={current.refresh} /></div> : null}
      {revenue.error ? <div className="mb-2"><ErrorBox error={revenue.error} onRetry={revenue.refresh} /></div> : null}
      {notice ? <p className="mb-2 text-xs font-semibold" style={{ color: 'var(--ok)' }}>{notice}</p> : null}
      {current.loading && !sub ? <Skeleton lines={3} /> : sub ? (
        <>
          <div className="mb-3 grid gap-2 sm:grid-cols-3 lg:grid-cols-4">
            <StatTile label={t.sa_plan} value={sub.planCode} />
            <StatTile label={t.sa_status} value={<StatusText code={sub.status} />} tone={saasTone(sub.status)} />
            <StatTile label={t.sa_revision} value={formatCount(sub.revision, lang)} tone="mute" />
            <StatTile label={t.sa_price} value={sub.priceAmount != null && sub.currency ? money(sub.priceAmount, sub.currency, lang) : t.sa_notConfigured} tone="info" />
          </div>
          <dl className="mb-3 grid gap-x-4 gap-y-1 text-xs sm:grid-cols-2">
            {sub.billingInterval ? <div className="flex justify-between gap-2"><dt className="st-faint">{t.sa_interval}</dt><dd>{sub.billingInterval === 'Yearly' ? t.sa_yearly : t.sa_monthly}</dd></div> : null}
            {sub.trialEndsAtUtc ? <div className="flex justify-between gap-2"><dt className="st-faint">{t.sa_trialEnds}</dt><dd className="tnum" dir="ltr">{formatDateTime(sub.trialEndsAtUtc, lang)}</dd></div> : null}
            {sub.currentPeriodEndUtc ? <div className="flex justify-between gap-2"><dt className="st-faint">{t.sa_periodEnd}</dt><dd className="tnum" dir="ltr">{formatDateTime(sub.currentPeriodEndUtc, lang)}</dd></div> : null}
            {sub.graceEndsAtUtc ? <div className="flex justify-between gap-2"><dt className="st-faint">{t.sa_graceEnds}</dt><dd className="tnum" dir="ltr">{formatDateTime(sub.graceEndsAtUtc, lang)}</dd></div> : null}
            {typeof sub.dunningAttempts === 'number' && sub.dunningAttempts > 0 ? <div className="flex justify-between gap-2"><dt className="st-faint">{t.sa_dunning}</dt><dd className="tnum" dir="ltr">{formatCount(sub.dunningAttempts, lang)}</dd></div> : null}
          </dl>
          <div className="mb-3 flex flex-wrap gap-2">
            {/* Resume is only valid while a cancellation is scheduled: the API
                rejects Cancelled/Expired subscriptions, so an immediately
                cancelled plan is not offered a resume here. */}
            {sub.status === 'CancellationPending' ? (
              <Button type="button" disabled={mutation.busy} onClick={() => void resume()}>{t.sa_resume}</Button>
            ) : (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => { setCancelMode('periodEnd'); setCancelOpen(true); }}>{t.sa_cancelAtEnd}</Button>
                <Button type="button" disabled={mutation.busy} onClick={() => { setCancelMode('immediate'); setCancelOpen(true); }}>{t.sa_cancelImmediate}</Button>
              </>
            )}
          </div>
          <p className="mb-3 text-xs st-faint">{t.sa_cancelNote}</p>
          {cancelOpen ? (
            <ConfirmDialog
              title={cancelMode === 'immediate' ? t.sa_cancelImmediate : t.sa_cancelAtEnd}
              body={
                <div className="flex flex-col gap-2">
                  <span>{t.sa_plan}: <strong>{sub.planCode}</strong></span>
                  <span>
                    {t.sa_periodEnd}:{' '}
                    <strong className="tnum" dir="ltr">
                      {sub.currentPeriodEndUtc ? formatDateTime(sub.currentPeriodEndUtc, lang) : '—'}
                    </strong>
                  </span>
                  <Field label={t.sa_effective}>
                    <Select
                      value={cancelMode}
                      onChange={(e) => setCancelMode(e.target.value === 'immediate' ? 'immediate' : 'periodEnd')}
                    >
                      <option value="periodEnd">{t.sa_atPeriodEnd}</option>
                      <option value="immediate">{t.sa_immediate}</option>
                    </Select>
                  </Field>
                  <span className="text-xs st-faint">{t.sa_cancelNote}</span>
                </div>
              }
              confirmLabel={cancelMode === 'immediate' ? t.sa_cancelImmediate : t.sa_cancelAtEnd}
              cancelLabel={t.cancel}
              danger={cancelMode === 'immediate'}
              busy={mutation.busy}
              onConfirm={() => void cancel(cancelMode === 'immediate')}
              onCancel={() => setCancelOpen(false)}
            />
          ) : null}
        </>
      ) : <Empty title={t.sa_subscription}>{t.sa_noSubscription}</Empty>}

      <p className="mb-1.5 text-xs font-semibold st-mute">{t.sa_pendingChanges}</p>
      {changes.error ? <ErrorBox error={changes.error} onRetry={changes.refresh} /> : changes.loading && !changes.data ? <Skeleton lines={1} /> : (changes.data ?? []).length === 0 ? (
        <Empty title={t.sa_pendingChanges}>{t.sa_noPendingChanges}</Empty>
      ) : (
        <ul className="mb-3 grid gap-1.5">
          {(changes.data ?? []).map((c) => (
            <li key={c.requestId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs">
              <span className="min-w-0"><span className="tnum font-semibold" dir="ltr">{c.fromPlanCode} → {c.toPlanCode}</span> · {c.effectiveMode === 'Immediate' ? t.sa_immediate : t.sa_atPeriodEnd}</span>
              <span className="flex items-center gap-2">
                <Pill tone={saasTone(c.status)}><StatusText code={c.status} /></Pill>
                {c.status === 'Pending' ? <SecondaryButton type="button" className="text-[0.68rem]" onClick={() => void cancelRequest(c.requestId)}>{t.sa_cancelRequest}</SecondaryButton> : null}
              </span>
            </li>
          ))}
        </ul>
      )}

      {revenue.data ? (
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <p className="text-xs font-semibold">{t.sa_revenue}</p>
          <div className="mt-2 grid gap-1 text-xs sm:grid-cols-2">
            <div>
              <p className="st-faint">{t.sa_contractedMonthly}</p>
              {revenue.data.contractedMonthly.length === 0 ? <p className="st-faint">{t.empty}</p> : revenue.data.contractedMonthly.map((c) => (
                <p key={c.currency} className="tnum font-semibold" dir="ltr">{money(c.amount, c.currency, lang)}</p>
              ))}
            </div>
            <div>
              <p className="st-faint">{t.sa_collected}</p>
              {revenue.data.collected.length === 0 ? <p className="st-faint">{t.sa_noPayments}</p> : revenue.data.collected.map((c) => (
                <p key={c.currency} className="tnum font-semibold" dir="ltr">{money(c.amount, c.currency, lang)}</p>
              ))}
            </div>
          </div>
          <p className="mt-2 text-[0.68rem] st-faint">{t.sa_revenueNote}</p>
        </div>
      ) : null}

      {history.data && history.data.length > 1 ? (
        <>
          <p className="mt-4 text-xs font-semibold st-mute">{t.sa_revision}</p>
          <ul className="mt-1.5 flex flex-col gap-1.5">
            {history.data.map((h) => (
              <li key={h.subscriptionId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs">
                <span className="min-w-0 truncate"><span className="tnum font-semibold" dir="ltr">{h.planCode}</span> · <span className="tnum" dir="ltr">{formatCount(h.revision, lang)}</span></span>
                <span className="flex shrink-0 items-center gap-2">
                  <Pill tone={saasTone(h.status)}><StatusText code={h.status} /></Pill>
                  <span className="tnum st-faint" dir="ltr">{formatDateTime(h.startedAtUtc, lang)}</span>
                </span>
              </li>
            ))}
          </ul>
        </>
      ) : null}
      <p className="mt-2 text-xs opacity-70">{t.sa_entitlementNote}</p>
    </Section>
  );
}

function PriceList({ plan }: { plan: PlanEntry }) {
  const { t, lang } = useLang();
  if (plan.prices.length === 0) return <p className="mt-1 text-xs st-faint">{t.sa_noPrice}</p>;
  return (
    <ul className="mt-2 grid gap-1">
      {plan.prices.map((p) => (
        <li key={p.priceId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5 text-xs">
          <span className="tnum font-semibold" dir="ltr">{money(p.amount, p.currency, lang)}</span>
          <span className="st-faint">{p.interval === 'Yearly' ? t.sa_yearly : t.sa_monthly}</span>
          <span className="tnum st-faint" dir="ltr">
            {t.sa_memberLimit}: {p.memberLimit ?? '∞'} · {t.sa_branchLimit}: {p.branchLimit ?? '∞'}
          </span>
          {p.trialDays > 0 ? <span className="st-faint">{t.sa_trial}: {p.trialDays}</span> : null}
        </li>
      ))}
    </ul>
  );
}

function PlansTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const catalog = useApi<PlanEntry[]>(`/orgs/${orgId}/saas/catalog`);
  const current = useApi<Subscription>(`/orgs/${orgId}/saas/subscription/current`);
  const mutation = useMutation();
  const [selected, setSelected] = useState<string | null>(null);
  const [effective, setEffective] = useState('PeriodEnd');
  const [reason, setReason] = useState('');
  const [notice, setNotice] = useState('');

  async function request(planCode: string) {
    setNotice('');
    const ok = await mutation.run(() => api(`/orgs/${orgId}/saas/plan-change-requests`, {
      method: 'POST', body: JSON.stringify({ toPlanCode: planCode, effectiveMode: effective, reason }),
    }));
    if (ok) { setNotice(t.sa_requestSubmitted); setSelected(null); setReason(''); }
  }

  if (catalog.loading && !catalog.data) return <Section title={t.sa_plans}><Skeleton lines={3} /></Section>;
  if (catalog.error && !catalog.data) return <Section title={t.sa_plans}><ErrorBox error={catalog.error} onRetry={catalog.refresh} /></Section>;
  return (
    <Section title={t.sa_plans} hint={t.sa_entitlementNote}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {notice ? <p className="mb-2 text-xs font-semibold" style={{ color: 'var(--ok)' }}>{notice}</p> : null}
      {(catalog.data ?? []).length === 0 ? <Empty title={t.sa_plans}>{t.empty}</Empty> : (
        <ul className="grid gap-2 lg:grid-cols-3">
          {(catalog.data ?? []).map((p) => {
            const isCurrent = current.data?.planCode === p.code;
            return (
              <li key={p.code} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                <div className="flex items-center justify-between gap-2">
                  <span className="min-w-0 truncate text-sm font-semibold">{p.displayName}</span>
                  {isCurrent ? <Pill tone="ok">{t.sa_currentPlan}</Pill> : <span className="tnum text-[0.68rem] st-faint" dir="ltr">{p.code}</span>}
                </div>
                {p.description ? <p className="mt-1 text-xs st-faint">{p.description}</p> : null}
                <PriceList plan={p} />
                <p className="mt-2 text-[0.68rem] st-faint">{formatCount(p.features.length, lang)} {t.sa_features}</p>
                {!isCurrent && current.data ? (
                  selected === p.code ? (
                    <div className="mt-2 grid gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                      <Field label={t.sa_effective}>
                        <Select value={effective} onChange={(e) => setEffective(e.target.value)} aria-label={t.sa_effective}>
                          <option value="PeriodEnd">{t.sa_atPeriodEnd}</option>
                          <option value="Immediate">{t.sa_immediate}</option>
                        </Select>
                      </Field>
                      <Field label={t.sa_reason}>
                        <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
                      </Field>
                      <div className="flex gap-2">
                        <Button type="button" disabled={mutation.busy || reason.trim().length < 3} onClick={() => void request(p.code)}>{t.sa_requestChange}</Button>
                        <Button type="button" onClick={() => setSelected(null)}>{t.cancel}</Button>
                      </div>
                    </div>
                  ) : (
                    <SecondaryButton type="button" className="mt-2" onClick={() => { setSelected(p.code); setNotice(''); }}>{t.sa_requestChange}</SecondaryButton>
                  )
                ) : null}
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}

function BillingTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const billing = useApi<Billing>(`/orgs/${orgId}/saas/billing`);
  const catalog = useApi<PlanEntry[]>(`/orgs/${orgId}/saas/catalog`);
  const mutation = useMutation();
  const [planCode, setPlanCode] = useState('starter');
  const [interval, setInterval] = useState('Monthly');
  const [checkoutId, setCheckoutId] = useState<string | null>(null);
  const [notice, setNotice] = useState('');
  const [failed, setFailed] = useState(false);

  const plansWithPrice = (catalog.data ?? []).filter((p) => p.prices.length > 0);
  const selectedPlan = plansWithPrice.find((p) => p.code === planCode) ?? plansWithPrice[0];
  const prices = (selectedPlan?.prices ?? []).filter((p) => p.interval === interval);
  // A refresh/tab switch loses the local checkout id; a Pending server intent
  // is the resumable checkout — never invent one client-side.
  const pendingCheckout = billing.data?.checkouts.find((c) => c.status === 'Pending') ?? null;
  const activeCheckoutId = checkoutId ?? pendingCheckout?.checkoutId ?? null;

  async function startCheckout(event: FormEvent) {
    event.preventDefault();
    setNotice('');
    setFailed(false);
    let created: { value?: Checkout } = {};
    const ok = await mutation.run(async () => {
      created.value = await api<Checkout>(`/orgs/${orgId}/saas/billing/checkout`, {
        method: 'POST', body: JSON.stringify({ planCode: selectedPlan?.code ?? planCode, interval, currency: prices[0]?.currency ?? null }),
      });
    }, billing.refresh);
    if (ok && created.value) setCheckoutId(created.value.checkoutId);
  }
  async function sandboxComplete(success: boolean) {
    if (!activeCheckoutId) return;
    setNotice('');
    setFailed(false);
    const ok = await mutation.run(() => api(`/orgs/${orgId}/saas/billing/checkout/${activeCheckoutId}/sandbox-complete`, {
      method: 'POST', body: JSON.stringify({ success }),
    }), () => { billing.refresh(); });
    if (ok) {
      if (success) { setNotice(t.sa_sandboxNote); setFailed(false); }
      else { setNotice(t.sa_checkoutFailed); setFailed(true); }
      setCheckoutId(null);
    }
  }

  if (billing.loading && !billing.data) return <Section title={t.sa_billing}><Skeleton lines={3} /></Section>;
  if (billing.error && !billing.data) return (
    <Section title={t.sa_billing}>
      {isForbidden(billing.error) ? (
        <Empty title={t.sa_billing}>{t.errForbidden}</Empty>
      ) : (
        <ErrorBox error={billing.error} onRetry={billing.refresh} />
      )}
    </Section>
  );
  if (!billing.data) return <Section title={t.sa_billing}><Skeleton lines={3} /></Section>;
  const data = billing.data;
  return (
    <Section title={t.sa_billing} hint={t.sa_paymentHistory}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {notice ? <p className="mb-2 text-xs font-semibold" style={{ color: failed ? 'var(--warn)' : 'var(--ok)' }}>{notice}</p> : null}
      {failed && activeCheckoutId ? (
        <div className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs">
          <p className="mb-2">{t.sa_checkoutFailed}</p>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy} onClick={() => void sandboxComplete(true)}>{t.sa_simulateSuccess}</Button>
          </div>
        </div>
      ) : null}
      {!data.providerConfigured ? <p className="mb-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 text-xs">{t.sa_providerUnavailable}</p> : null}
      {data.subscription ? (
        <div className="mb-3 grid gap-2 sm:grid-cols-3">
          <StatTile label={t.sa_plan} value={data.subscription.planCode} />
          <StatTile label={t.sa_status} value={<StatusText code={data.subscription.status} />} tone={saasTone(data.subscription.status)} />
          <StatTile label={t.sa_price} value={data.subscription.priceAmount != null && data.subscription.currency ? money(data.subscription.priceAmount, data.subscription.currency, lang) : t.sa_notConfigured} />
        </div>
      ) : null}
      {data.providerConfigured && (!data.subscription || ['Draft', 'Cancelled', 'Expired'].includes(data.subscription.status)) ? (
        <form onSubmit={startCheckout} className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <div className="grid gap-2 sm:grid-cols-3">
            <Field label={t.sa_plan}>
              <Select value={selectedPlan?.code ?? planCode} onChange={(e) => setPlanCode(e.target.value)} aria-label={t.sa_plan}>
                {plansWithPrice.map((p) => <option key={p.code} value={p.code}>{p.displayName}</option>)}
              </Select>
            </Field>
            <Field label={t.sa_interval}>
              <Select value={interval} onChange={(e) => setInterval(e.target.value)} aria-label={t.sa_interval}>
                <option value="Monthly">{t.sa_monthly}</option>
                <option value="Yearly">{t.sa_yearly}</option>
              </Select>
            </Field>
            <div className="flex items-end">
              <Button type="submit" disabled={mutation.busy || prices.length === 0}>{t.sa_startCheckout}</Button>
            </div>
          </div>
          {prices.length === 0 ? <p className="mt-2 text-xs st-faint">{t.sa_noPrice}</p> : (
            <p className="tnum mt-2 text-xs st-mute" dir="ltr">{money(prices[0].amount, prices[0].currency, lang)} · {prices[0].trialDays > 0 ? `${t.sa_trial}: ${prices[0].trialDays}` : ''}</p>
          )}
        </form>
      ) : null}
      {activeCheckoutId && data.sandboxCompletionAvailable && !failed ? (
        <div className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs">
          <p className="mb-2">{t.sa_sandboxNote}</p>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy} onClick={() => void sandboxComplete(true)}>{t.sa_simulateSuccess}</Button>
            <Button type="button" disabled={mutation.busy} onClick={() => void sandboxComplete(false)}>{t.sa_simulateFailure}</Button>
          </div>
        </div>
      ) : null}

      <p className="mb-1.5 text-xs font-semibold st-mute">{t.sa_paymentHistory}</p>
      {data.payments.length === 0 ? <Empty title={t.sa_paymentHistory}>{t.sa_noPayments}</Empty> : (
        <div className="table-scroll mb-3 overflow-x-auto" role="region" tabIndex={0} aria-label={t.sa_paymentHistory}>
          <table className="w-full min-w-[520px] text-sm">
            <TableCaption>{t.sa_paymentHistory}</TableCaption>
            <thead><tr>
              <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_amount}</th>
              <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_kind}</th>
              <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_status}</th>
              <th scope="col" className="px-2 py-2 text-start font-semibold">{t.createdOn}</th>
            </tr></thead>
            <tbody>
              {data.payments.map((p) => (
                <tr key={p.paymentId} className="border-t border-[var(--border)]">
                  <td className="tnum px-2 py-2 font-semibold" dir="ltr">{money(p.amount, p.currency, lang)}</td>
                  <td className="px-2 py-2">{p.kind}</td>
                  <td className="px-2 py-2"><Pill tone={saasTone(p.status)}><StatusText code={p.status} /></Pill></td>
                  <td className="tnum px-2 py-2 text-xs" dir="ltr">{formatDateTime(p.occurredAtUtc, lang)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <p className="mb-1.5 text-xs font-semibold st-mute">{t.sa_checkouts}</p>
      {data.checkouts.length === 0 ? <Empty title={t.sa_checkouts}>{t.empty}</Empty> : (
        <ul className="grid gap-1.5">
          {data.checkouts.map((c) => (
            <li key={c.checkoutId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs">
              <span className="tnum" dir="ltr">{c.planCode} · {money(c.amount, c.currency, lang)}</span>
              <span className="flex items-center gap-2"><Pill tone={saasTone(c.status)}>{c.status}</Pill><span className="tnum st-faint" dir="ltr">{formatDateTime(c.createdAtUtc, lang)}</span></span>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

/** Entitlement keys are internal catalog slugs (`asset.library`). Show the
 *  localized capability name from the dictionary (same `saasFeature_*` table the
 *  landing pricing section uses); an unknown slug falls back to its raw code —
 *  never to an invented label. */
function entitlementName(t: Dict, featureKey: string): string {
  const label = t[`saasFeature_${featureKey.replace(/\./g, '_')}` as keyof Dict];
  return typeof label === 'string' && label.trim().length > 0 ? label : featureKey;
}

function EntitlementsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<Entitlement[]>(`/orgs/${orgId}/saas/entitlements`);
  if (list.loading && !list.data) return <Section title={t.sa_entitlements} hint={t.sa_entitlementNote}><Skeleton lines={5} /></Section>;
  if (list.error && !list.data) return (
    <Section title={t.sa_entitlements} hint={t.sa_entitlementNote}>
      {isForbidden(list.error) ? (
        <Empty title={t.sa_entitlements}>{t.errForbidden}</Empty>
      ) : (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      )}
    </Section>
  );
  if ((list.data ?? []).length === 0) return <Section title={t.sa_entitlements} hint={t.sa_entitlementNote}><Empty title={t.sa_entitlements}>{t.empty}</Empty></Section>;
  return (
    <Section title={t.sa_entitlements} hint={t.sa_entitlementNote}>
      {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
      <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
        {(list.data ?? []).map((e) => (
          <li key={e.featureKey} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
            <div className="flex items-start justify-between gap-2">
              <span className="min-w-0 break-words text-sm font-semibold">{entitlementName(t, e.featureKey)}</span>
              <Pill tone={e.allowed ? 'ok' : 'mute'}>{e.allowed ? t.sa_allowed : t.sa_denied}</Pill>
            </div>
            <p className="mt-1 break-words text-xs st-faint">{e.source}{e.code ? ` · ${e.code}` : ''} · {e.reason}</p>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function UsageTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<Meter[]>(`/orgs/${orgId}/saas/usage`);
  const quota = useApi<Quota>(`/orgs/${orgId}/saas/quota`);
  if (list.loading && !list.data) return <Section title={t.sa_usage} hint={t.sa_usageHint}><Skeleton lines={5} /></Section>;
  if (list.error && !list.data) return (
    <Section title={t.sa_usage} hint={t.sa_usageHint}>
      {isForbidden(list.error) ? (
        <Empty title={t.sa_usage}>{t.errForbidden}</Empty>
      ) : (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      )}
    </Section>
  );
  const rows = quota.data?.meters ?? [];
  const q = (key: string) => rows.find((r) => r.meterKey === key);
  const statusLabel = (status: string) => status === 'limit-reached' ? t.sa_usageLimitReached
    : status === 'approaching' ? t.sa_usageApproaching : status === 'inactive' ? t.sa_usageInactive
      : status === 'unlimited' ? t.sa_usageUnlimited : '';
  return (
    <Section title={t.sa_usage} hint={t.sa_usageHint}>
      {quota.data?.gateReason ? <p className="mb-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 text-xs">{quota.data.gateReason}</p> : null}
      <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
        {(list.data ?? []).map((m) => {
          const limit = m.meterKey === 'members.active' ? q('members.active') : m.meterKey === 'branches.total' ? q('branches.total') : m.meterKey === 'storage.used-bytes' ? q('storage.used-bytes') : undefined;
          const pct = limit?.limit ? Math.min(100, Math.round((limit.current / limit.limit) * 100)) : 0;
          return (
            <li key={m.meterKey} className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
              <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--accent)]" />
              <div className="flex items-center justify-between gap-2">
                <span className="min-w-0 truncate text-xs font-semibold st-mute">{m.displayName}</span>
                {limit ? <Pill tone={limit.status === 'limit-reached' ? 'warn' : 'mute'}>{statusLabel(limit.status) || m.window}</Pill> : <span className="tnum text-[0.68rem] st-faint" dir="ltr">{m.window}</span>}
              </div>
              <p className="tnum mt-1 truncate text-2xl font-bold leading-none" dir="ltr">{formatCount(m.value, lang)} <span className="text-xs font-medium st-mute">{m.unit}</span></p>
              {limit?.limit != null ? (
                <>
                  <div className="mt-2 h-1.5 overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-2)]" aria-hidden>
                    <span className="block h-full rounded-[var(--r-pill)]" style={{ inlineSize: `${Math.max(3, pct)}%`, background: pct >= 100 ? 'var(--warn)' : 'var(--accent)' }} />
                  </div>
                  <p className="tnum mt-1 text-[0.68rem] st-faint" dir="ltr">{t.sa_usageLimit}: {formatCount(limit.limit, lang)} · {t.sa_usageRemaining}: {limit.remaining == null ? '—' : formatCount(limit.remaining, lang)}</p>
                </>
              ) : null}
              <p className="mt-1 break-words text-[0.7rem] st-faint">{m.countingRule} · <span className="tnum" dir="ltr">{m.meterKey}</span></p>
            </li>
          );
        })}
      </ul>
    </Section>
  );
}

function ExportsTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<ExportManifest[]>(`/orgs/${orgId}/saas/exports`);
  const mutation = useMutation();
  const [scope, setScope] = useState('cases');
  async function request(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() => api(`/orgs/${orgId}/saas/exports`, { method: 'POST', body: JSON.stringify({ scope, format: 'json' }) }));
    list.refresh();
  }
  return (
    <Section title={t.sa_exports} hint={t.sa_exportsHint}>
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <form onSubmit={request} className="mb-3 max-w-xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
        <div className="grid gap-2.5 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
          <Field label={t.sa_scope}><TextInput value={scope} onChange={(e) => setScope(e.target.value)} dir="ltr" className="tnum" /></Field>
          <Button type="submit" disabled={mutation.busy}>{t.sa_request}</Button>
        </div>
      </form>
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? (
        isForbidden(list.error) ? (
          <Empty title={t.sa_exports}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : (list.data ?? []).length === 0 ? <Empty title={t.sa_exports}>{t.sa_noExports}</Empty> : (
        <div className="table-scroll max-h-[60vh] overflow-y-auto" role="region" tabIndex={0} aria-label={t.sa_exports}>
          <table className="w-full min-w-[560px] text-sm">
            <TableCaption>{t.sa_exports}</TableCaption>
            <thead><tr>
              <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.sa_scope}</th>
              <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.sa_status}</th>
              <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.createdOn}</th>
            </tr></thead>
            <tbody>
              {(list.data ?? []).map((e, index) => (
                <tr key={e.exportId} className={index % 2 === 1 ? 'bg-[var(--surface-tint)]' : undefined}>
                  <td className="px-3 py-2.5"><span className="tnum block truncate font-semibold" dir="ltr">{e.scope}.{e.format}</span><span className="tnum block truncate text-xs st-faint" dir="ltr">{e.resultSummary ?? e.exportId.slice(0, 8)}</span></td>
                  <td className="px-3 py-2.5"><Pill tone={saasTone(e.status)}><StatusText code={e.status} /></Pill></td>
                  <td className="tnum whitespace-nowrap px-3 py-2.5 text-xs st-mute" dir="ltr">{formatDateTime(e.createdAtUtc, lang)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Section>
  );
}

function PlatformTab() {
  const { t, lang } = useLang();
  const overview = useApi<PlatformOverview>('/platform/saas/tenants');
  const pending = useApi<PlanChange[]>('/platform/saas/plan-change-requests');
  const events = useApi<BillingEvent[]>('/platform/saas/billing-events?cap=25');
  const mutation = useMutation();
  const [notice, setNotice] = useState('');
  const [planCode, setPlanCode] = useState('starter');
  const [interval, setInterval] = useState('Monthly');
  const [currency, setCurrency] = useState('USD');
  const [amount, setAmount] = useState('');
  const [trial, setTrial] = useState('0');
  const [grace, setGrace] = useState('0');
  const [memberLimit, setMemberLimit] = useState('');
  const [branchLimit, setBranchLimit] = useState('');
  // A published price is a global, tenant-wide value: reject a zero/NaN amount
  // and a non-ISO currency before the request leaves the form.
  const amountValue = Number(amount);
  const amountValid = amount.trim() !== '' && Number.isFinite(amountValue) && amountValue > 0;
  const currencyValid = /^[A-Za-z]{3}$/.test(currency.trim());

  async function decide(requestId: string, approve: boolean) {
    setNotice('');
    const ok = await mutation.run(() => api(`/platform/saas/plan-change-requests/${requestId}/decision`, {
      method: 'POST', body: JSON.stringify({ approve, note: null }),
    }), () => { pending.refresh(); overview.refresh(); });
    if (ok) setNotice(t.sa_decisionSaved);
  }
  async function publish(event: FormEvent) {
    event.preventDefault();
    setNotice('');
    const ok = await mutation.run(() => api('/platform/saas/prices', {
      method: 'POST',
      body: JSON.stringify({
        planCode, interval, currency, amount: Number(amount),
        trialDays: Number(trial), graceDays: Number(grace),
        memberLimit: memberLimit ? Number(memberLimit) : null,
        branchLimit: branchLimit ? Number(branchLimit) : null,
        storageLimitBytes: null, effectiveFromUtc: null,
      }),
    }));
    if (ok) setNotice(t.sa_pricePublished);
  }

  return (
    <>
      <Section title={t.sa_platform} hint={t.sa_adminOnly}>
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {notice ? <p className="mb-2 text-xs font-semibold" style={{ color: 'var(--ok)' }}>{notice}</p> : null}
        {overview.loading && !overview.data ? <Skeleton lines={3} /> : overview.error && !overview.data ? <ErrorBox error={overview.error} onRetry={overview.refresh} /> : !overview.data ? null : (
          <>
            <div className="mb-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
              <StatTile label={t.sa_platformTenants} value={formatCount(overview.data.tenants.length, lang)} />
              <StatTile label={t.sa_pendingApprovals} value={formatCount(overview.data.pendingPlanChanges, lang)} tone={overview.data.pendingPlanChanges > 0 ? 'warn' : 'ok'} />
              <StatTile label={t.sa_billingEvents} value={formatCount(overview.data.recentBillingEvents, lang)} tone="mute" />
              <StatTile label={t.sa_contractedMonthly} value={overview.data.revenue.contractedMonthly.length === 0 ? t.sa_notConfigured : overview.data.revenue.contractedMonthly.map((c) => money(c.amount, c.currency, lang)).join(' · ')} />
            </div>
            {overview.data.tenants.length === 0 ? <Empty title={t.sa_platformTenants}>{t.sa_noTenants}</Empty> : (
              <div className="table-scroll overflow-x-auto" role="region" tabIndex={0} aria-label={t.sa_platformTenants}>
                <table className="w-full min-w-[720px] text-sm">
                  <TableCaption>{t.sa_platformTenants}</TableCaption>
                  <thead><tr>
                    <th scope="col" className="px-2 py-2 text-start font-semibold">{t.organization}</th>
                    <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_plan}</th>
                    <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_status}</th>
                    <th scope="col" className="px-2 py-2 text-start font-semibold">{t.sa_price}</th>
                  </tr></thead>
                  <tbody>
                    {overview.data.tenants.map((row) => (
                      <tr key={row.orgId} className="border-t border-[var(--border)]">
                        <td className="min-w-0 truncate px-2 py-2">{row.displayName}</td>
                        <td className="tnum px-2 py-2" dir="ltr">{row.planCode ?? '—'}</td>
                        <td className="px-2 py-2">{row.subscriptionStatus ? <Pill tone={saasTone(row.subscriptionStatus)}><StatusText code={row.subscriptionStatus} /></Pill> : '—'}</td>
                        <td className="tnum px-2 py-2" dir="ltr">{row.priceAmount != null && row.currency ? money(row.priceAmount, row.currency, lang) : '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <p className="mt-2 text-[0.68rem] st-faint">{overview.data.note}</p>
          </>
        )}
      </Section>

      <Section title={t.sa_pendingApprovals} hint={t.sa_pendingApprovalsHint}>
        {pending.error ? <ErrorBox error={pending.error} onRetry={pending.refresh} /> : pending.loading && !pending.data ? <Skeleton lines={2} /> : (pending.data ?? []).length === 0 ? <Empty title={t.sa_pendingApprovals}>{t.sa_noPendingChanges}</Empty> : (
          <ul className="grid gap-1.5">
            {(pending.data ?? []).map((c) => (
              <li key={c.requestId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs">
                <span className="min-w-0">
                  <span className="tnum font-semibold" dir="ltr">{c.fromPlanCode} → {c.toPlanCode}</span>
                  {' · '}{c.effectiveMode === 'Immediate' ? t.sa_immediate : c.effectiveMode === 'NextCycle' ? t.sa_atPeriodEnd : c.effectiveMode}{' · '}{c.reason}
                  <span className="tnum ms-2 st-faint" dir="ltr" title={c.orgId}>{c.orgId.slice(0, 8)}</span>
                </span>
                <span className="flex items-center gap-2">
                  <Button type="button" aria-label={`${t.sa_approve}: ${c.fromPlanCode} → ${c.toPlanCode} (${c.orgId.slice(0, 8)})`} onClick={() => void decide(c.requestId, true)}>{t.sa_approve}</Button>
                  <Button type="button" aria-label={`${t.sa_reject}: ${c.fromPlanCode} → ${c.toPlanCode} (${c.orgId.slice(0, 8)})`} onClick={() => void decide(c.requestId, false)}>{t.sa_reject}</Button>
                </span>
              </li>
            ))}
          </ul>
        )}
      </Section>

      <Section title={t.sa_publishPrice} hint={t.sa_publishPriceHint}>
        <form onSubmit={publish} className="grid max-w-3xl gap-2 sm:grid-cols-2 lg:grid-cols-3">
          <Field label={t.sa_plan}>
            <Select value={planCode} onChange={(e) => setPlanCode(e.target.value)} aria-label={t.sa_plan}>
              {['starter', 'growth', 'enterprise'].map((p) => <option key={p} value={p}>{p}</option>)}
            </Select>
          </Field>
          <Field label={t.sa_interval}>
            <Select value={interval} onChange={(e) => setInterval(e.target.value)} aria-label={t.sa_interval}>
              <option value="Monthly">{t.sa_monthly}</option>
              <option value="Yearly">{t.sa_yearly}</option>
            </Select>
          </Field>
          <Field label={t.sa_currency}><TextInput value={currency} onChange={(e) => setCurrency(e.target.value.toUpperCase())} maxLength={3} dir="ltr" /></Field>
          <Field label={t.sa_amount}><TextInput value={amount} onChange={(e) => setAmount(e.target.value)} inputMode="decimal" dir="ltr" /></Field>
          <Field label={t.sa_trial}><TextInput value={trial} onChange={(e) => setTrial(e.target.value)} inputMode="numeric" dir="ltr" /></Field>
          <Field label={t.sa_grace}><TextInput value={grace} onChange={(e) => setGrace(e.target.value)} inputMode="numeric" dir="ltr" /></Field>
          <Field label={t.sa_memberLimit}><TextInput value={memberLimit} onChange={(e) => setMemberLimit(e.target.value)} inputMode="numeric" dir="ltr" /></Field>
          <Field label={t.sa_branchLimit}><TextInput value={branchLimit} onChange={(e) => setBranchLimit(e.target.value)} inputMode="numeric" dir="ltr" /></Field>
          <div className="flex items-end"><Button type="submit" disabled={mutation.busy || !amountValid || !currencyValid}>{t.sa_publishPrice}</Button></div>
        {!amountValid ? <p className="form-feedback" data-kind="error">{t.errValidation}</p> : null}
        </form>
      </Section>

      <Section title={t.sa_billingEvents} hint={t.sa_billingEventsHint}>
        {events.error ? <ErrorBox error={events.error} onRetry={events.refresh} /> : events.loading && !events.data ? <Skeleton lines={2} /> : (events.data ?? []).length === 0 ? <Empty title={t.sa_billingEvents}>{t.empty}</Empty> : (
          <ul className="grid gap-1">
            {(events.data ?? []).map((e) => (
              <li key={e.providerEventId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                <span className="tnum min-w-0 truncate" dir="ltr">{e.eventType}</span>
                <span className="flex items-center gap-2"><Pill tone={saasTone(e.status)}><StatusText code={e.status} /></Pill><span className="tnum st-faint" dir="ltr">{formatDateTime(e.receivedAtUtc, lang)}</span></span>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </>
  );
}
