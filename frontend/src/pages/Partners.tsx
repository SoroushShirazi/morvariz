// Feature 46: partner developer portal — registry, credentials (issue/rotate/
// revoke with one-time reveal), webhook subscriptions (signing secret shown
// once, rotation, enable/disable), delivery history with attempt timeline +
// replay, redacted integration activity, developer quickstart. Secrets are
// never persisted client-side beyond the one-time reveal state.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { useParams } from 'react-router';
import { Activity, BookOpen, Copy, KeyRound, Terminal, Webhook } from 'lucide-react';
import { api } from '../api/client';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import {
  Button, ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, SecondaryButton, Section,
  Skeleton, StatusText, TextInput, useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

type Tab = 'partners' | 'deliveries' | 'activity' | 'developer' | 'contracts';

interface Partner {
  partnerId: string;
  name: string;
  applicationName: string;
  status: string;
  isTest: boolean;
  /** What the partner asked for at registration. Older payloads omit it. */
  requestedScopes?: string[];
  approvedScopes: string[];
  createdAtUtc: string;
}

// Mirrors PartnerScopes.All on the server: the registration request and the
// approval decision can only carry these. There is no public scope-catalog
// endpoint, so the picker keeps the contract list locally.
const PARTNER_SCOPES: string[] = [
  'partner.cases.read',
  'partner.orders.submit',
  'partner.orders.read',
  'partner.handoffs.read',
  'partner.shipments.read',
  'partner.catalog.read',
  'partner.invoices.read',
];

// Every scope in the server catalog now has a readable dictionary label, so
// /partners never renders a raw `partner.*` id inline. The machine ids stay
// copyable on /roles, which is the deliberate technical surface.
const SCOPE_KEYS: Record<string, string> = {
  'partner.cases.read': 'pt_scopeCases',
  'partner.orders.submit': 'pt_scopeOrdersSubmit',
  'partner.orders.read': 'pt_scopeOrdersRead',
  'partner.handoffs.read': 'pt_scopeHandoffsRead',
  'partner.shipments.read': 'pt_scopeShipments',
  'partner.catalog.read': 'pt_scopeCatalog',
  'partner.invoices.read': 'pt_scopeInvoicesRead',
};

interface Credential {
  credentialId: string;
  keyPrefix: string;
  label: string;
  expiresAtUtc?: string | null;
  revokedAtUtc?: string | null;
  lastUsedAtUtc?: string | null;
  createdAtUtc: string;
}

interface Subscription {
  subscriptionId: string;
  eventType: string;
  callbackUrl: string;
  isTestOnly: boolean;
  isActive: boolean;
}

interface Delivery {
  deliveryId: string;
  subscriptionId: string;
  eventId: string;
  eventType: string;
  status: string;
  attemptCount: number;
  nextAttemptUtc?: string | null;
  lastError?: string | null;
}

interface Attempt {
  attemptId: string;
  attemptNumber: number;
  outcome: string;
  httpStatus?: number | null;
  durationMs: number;
  failureCategory?: string | null;
  error?: string | null;
  startedAtUtc: string;
  finishedAtUtc?: string | null;
}

interface ActivityRow {
  activityId: string;
  partnerId?: string | null;
  kind: string;
  endpoint?: string | null;
  method?: string | null;
  outcome: string;
  httpStatus?: number | null;
  durationMs?: number | null;
  errorCategory?: string | null;
  correlationId?: string | null;
  createdAtUtc: string;
}

function statusTone(status: string): 'ok' | 'warn' | 'info' | 'mute' {
  if (status === 'Approved' || status === 'Succeeded' || status === 'Delivered' || status === 'DeliveredSimulated') return 'ok';
  if (status === 'Suspended' || status === 'Failed' || status === 'Revoked' || status === 'Rejected' || status === 'DeadLetter') return 'warn';
  if (status === 'PendingReview' || status === 'Pending' || status === 'Processing' || status === 'Retrying') return 'info';
  return 'mute';
}

const PARTNER_INK: Record<'ok' | 'warn' | 'info' | 'mute', string> = {
  ok: 'var(--ok)',
  warn: 'var(--err)',
  info: 'var(--info)',
  mute: 'var(--ink-3)',
};

function StatusChip({ status, label }: { status: string; label?: string }) {
  const ink = PARTNER_INK[statusTone(status)];
  return (
    <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.68rem] font-semibold"
      style={{ color: ink }}>
      <span aria-hidden className="size-1.5 rounded-full" style={{ backgroundColor: ink }} />
      {label ?? <StatusText code={status} />}
    </span>
  );
}

/** Partner lifecycle codes are not all in the shared status map: name the
 * ones that are, and keep honest technical labels for the rest. */
function PartnerStatusChip({ status }: { status: string }) {
  const { t } = useLang();
  const label =
    status === 'PendingReview' ? t.inReview
      : status === 'Suspended' ? t.stSuspended
        : status === 'Revoked' ? t.pt_revoked
          : undefined;
  return <StatusChip status={status} label={label} />;
}

function ScopeLabel({ scope }: { scope: string }) {
  const { t } = useLang();
  const dict = t as unknown as Record<string, string>;
  const key = SCOPE_KEYS[scope];
  if (!key) {
    return <code dir="ltr" className="font-mono text-[0.68rem]">{scope}</code>;
  }
  return <>{dict[key] ?? scope}</>;
}

function ScopeList({ scopes, emptyLabel }: { scopes: string[]; emptyLabel: string }) {
  if (scopes.length === 0) return <span className="text-xs st-faint">{emptyLabel}</span>;
  return (
    <span className="flex flex-wrap gap-1">
      {scopes.map((s) => (
        <span key={s} title={s}
          className={`rounded-full border border-[var(--border)] bg-[var(--surface-2)] px-2 py-0.5 text-[0.65rem] st-mute ${
            SCOPE_KEYS[s] ? 'font-semibold' : 'font-mono'
          }`}>
          <ScopeLabel scope={s} />
        </span>
      ))}
    </span>
  );
}

/** Shared scope picker for registration requests and approval grants. Only the
 * checked scopes are posted — no default widening. */
function ScopeChoices({
  label, scopes, selected, onToggle,
}: {
  label: string;
  scopes: string[];
  selected: string[];
  onToggle: (scope: string) => void;
}) {
  return (
    <fieldset>
      <legend className="mb-1.5 block text-[0.8125rem] font-semibold">{label}</legend>
      <div className="flex flex-col overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)]">
        {scopes.map((scope) => (
          <label
            key={scope}
            className="flex min-h-[44px] cursor-pointer flex-wrap items-center gap-2 border-b border-[var(--border)] px-2.5 py-2 text-xs transition-colors last:border-0 hover:bg-[var(--surface-tint)]"
          >
            <input
              type="checkbox"
              className="h-4 w-4 shrink-0 accent-[var(--accent)]"
              checked={selected.includes(scope)}
              onChange={() => onToggle(scope)}
            />
            <span className="min-w-0"><ScopeLabel scope={scope} /></span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}

function toggleScope(scopes: string[], scope: string): string[] {
  return scopes.includes(scope) ? scopes.filter((s) => s !== scope) : [...scopes, scope];
}

async function copyText(value: string, onDone: () => void, onFail: () => void) {
  try {
    await navigator.clipboard.writeText(value);
    onDone();
  } catch {
    onFail();
  }
}

function SecretReveal({ value, hint, copiedLabel, copyLabel }: {
  value: string; hint: string; copiedLabel: string; copyLabel: string;
}) {
  const [copied, setCopied] = useState(false);
  const [failed, setFailed] = useState(false);
  return (
    <div className="mb-3 overflow-hidden rounded-[var(--r-md)] border border-[var(--warn)]">
      <p className="flex items-center gap-1.5 bg-[var(--warn-soft)] px-2.5 py-1 text-xs font-semibold text-[var(--warn)]">
        <KeyRound className="size-3.5" aria-hidden />
        {hint}
      </p>
      <div className="flex items-start gap-2 bg-[var(--surface)] px-2.5 py-2">
        <code className="min-w-0 flex-1 break-all font-mono text-xs" dir="ltr">{value}</code>
        <button
          type="button"
          onClick={() => void copyText(value, () => { setCopied(true); setFailed(false); }, () => setFailed(true))}
          className="inline-flex shrink-0 items-center gap-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-2)] px-2 py-1 text-xs font-semibold">
          <Copy className="size-3" aria-hidden />
          {copied ? copiedLabel : copyLabel}
        </button>
      </div>
      {failed ? <p className="bg-[var(--surface)] px-2.5 pb-2 text-xs st-faint" dir="ltr">{value}</p> : null}
    </div>
  );
}

export function PartnersPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [tab, setTab] = useState<Tab>('partners');
  const tabs: Tab[] = ['partners', 'deliveries', 'activity', 'developer', 'contracts'];
  return (
    <Page title={t.pt_partners} eyebrow={t.integrations} description={t.partnersHint}>
      <div aria-label={t.partners} role="tablist"
        className="mb-4 flex flex-wrap gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
        {tabs.map((k) => (
          <button
            key={k}
            type="button"
            role="tab"
            aria-selected={tab === k}
            onClick={() => setTab(k)}
            className={`min-h-[44px] rounded-[var(--r-sm)] px-3.5 text-sm font-semibold transition-[background-color,color,box-shadow] duration-[var(--dur-std)] ${
              tab === k
                ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                : 'st-mute hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]'
            }`}
          >
            {t[`pt_${k}` as keyof typeof t] as string}
          </button>
        ))}
      </div>
      {tab === 'partners' ? <PartnersTab orgId={orgId ?? ''} /> : null}
      {tab === 'deliveries' ? <DeliveriesTab orgId={orgId ?? ''} /> : null}
      {tab === 'activity' ? <ActivityTab orgId={orgId ?? ''} /> : null}
      {tab === 'developer' ? <DeveloperTab /> : null}
      {tab === 'contracts' ? <ContractsTab /> : null}
    </Page>
  );
}

function PartnersTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<Partner[]>(`/orgs/${orgId}/partners`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [appName, setAppName] = useState('');
  const [requestedScopes, setRequestedScopes] = useState<string[]>(['partner.cases.read']);
  const [openId, setOpenId] = useState<string | null>(null);

  async function register(event: FormEvent) {
    event.preventDefault();
    if (!name.trim() || !appName.trim()) return;
    await mutation.run(() =>
      api(`/orgs/${orgId}/partners`, {
        method: 'POST',
        body: JSON.stringify({ name: name.trim(), applicationName: appName.trim(), contact: null, documentation: null, requestedScopes, isTest: true }),
      }).then(() => {
        setName('');
        setAppName('');
        setRequestedScopes(['partner.cases.read']);
      }), list.refresh);
  }

  return (
    <div className="flex flex-col gap-4">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.pt_register} hint={t.pt_registerHint}>
        <form onSubmit={register} className="grid max-w-2xl gap-2 sm:grid-cols-2">
          <Field label={t.pt_partnerName}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
          </Field>
          <Field label={t.pt_appName}>
            <TextInput value={appName} onChange={(e) => setAppName(e.target.value)} maxLength={200} required />
          </Field>
          <div className="sm:col-span-2">
            <ScopeChoices
              label={t.permissions}
              scopes={PARTNER_SCOPES}
              selected={requestedScopes}
              onToggle={(scope) => setRequestedScopes((prev) => toggleScope(prev, scope))}
            />
          </div>
          <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy || !name.trim() || !appName.trim()}>{t.create}</Button></div>
        </form>
      </Section>
      <Section title={t.pt_partners} hint={`${list.data?.length ?? '—'}`}>
        {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.pt_noPartners}</Empty> : (
          <ul className="flex flex-col gap-2">
            {list.data.map((p) => (
              <li key={p.partnerId} className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
                <button
                  type="button"
                  onClick={() => setOpenId(openId === p.partnerId ? null : p.partnerId)}
                  aria-expanded={openId === p.partnerId}
                  className="flex w-full flex-col gap-2 p-3 text-start transition-colors hover:bg-[var(--surface-tint)]"
                >
                  <span className="flex w-full items-start justify-between gap-2">
                    <span className="flex min-w-0 items-center gap-2.5">
                      <span className="inline-flex size-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                        <KeyRound className="size-4" aria-hidden />
                      </span>
                      <span className="min-w-0">
                        <span className="tnum block truncate text-sm font-semibold">{p.name}</span>
                        <span className="tnum block truncate text-[0.68rem] st-faint">{p.applicationName}</span>
                      </span>
                    </span>
                    <span className="flex shrink-0 flex-wrap items-center justify-end gap-1">
                      {p.isTest ? (
                        <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 text-[0.65rem] font-semibold st-mute">{t.pt_test}</span>
                      ) : null}
                      <PartnerStatusChip status={p.status} />
                    </span>
                  </span>
                  <ScopeList scopes={p.approvedScopes} emptyLabel={t.pt_noScopes} />
                </button>
                {openId === p.partnerId ? (
                  <PartnerDetail orgId={orgId} partner={p} onChanged={list.refresh} />
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function PartnerDetail({ orgId, partner, onChanged }: {
  orgId: string; partner: Partner; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const creds = useApi<Credential[]>(`/orgs/${orgId}/partners/${partner.partnerId}/credentials`);
  const subs = useApi<Subscription[]>(`/orgs/${orgId}/partners/${partner.partnerId}/subscriptions`);
  const [label, setLabel] = useState('');
  const [callbackUrl, setCallbackUrl] = useState('');
  const [eventType, setEventType] = useState('case.status.changed');
  const [testOnly, setTestOnly] = useState(true);
  const [decision, setDecision] = useState<'Approved' | 'Suspended' | 'Revoked' | null>(null);
  const [approvedScopes, setApprovedScopes] = useState<string[]>([]);
  const [confirmRevoke, setConfirmRevoke] = useState<string | null>(null);
  const [confirmRotate, setConfirmRotate] = useState<string | null>(null);
  const [confirmSecretRotate, setConfirmSecretRotate] = useState<string | null>(null);
  const [confirmDisable, setConfirmDisable] = useState<string | null>(null);
  const [issuedKey, setIssuedKey] = useState<string | null>(null);
  const [issuedSecret, setIssuedSecret] = useState<{ secret: string; version: number } | null>(null);
  const [subSecrets, setSubSecrets] = useState<Record<string, { secret: string; version: number }>>({});

  // Approval choices come from the partner's own request (plus anything
  // already approved). Older payloads that omit requestedScopes fall back to
  // the supported catalog with nothing pre-selected, so an approval can never
  // silently widen what the partner asked for.
  const requestedScopes = partner.requestedScopes ?? [];
  const scopeChoices = (() => {
    const known = [...requestedScopes, ...partner.approvedScopes];
    return known.length > 0 ? [...new Set(known)] : PARTNER_SCOPES;
  })();

  function openApprove() {
    // Reactivating keeps the current grant as the baseline; a first approval
    // starts from the partner's own request. Never invent a broader set.
    const initial = partner.status === 'Suspended' || partner.status === 'Revoked'
      ? partner.approvedScopes
      : requestedScopes;
    setApprovedScopes(initial);
    setDecision('Approved');
  }

  async function decide(status: 'Suspended' | 'Revoked') {
    const ok = await mutation.run(() =>
      api(`/orgs/${orgId}/partners/${partner.partnerId}/decision`, {
        method: 'POST',
        body: JSON.stringify({ status, approvedScopes: [], note: null }),
      }));
    if (ok) {
      setDecision(null);
      onChanged();
    }
  }

  async function approve() {
    if (approvedScopes.length === 0) return;
    const ok = await mutation.run(() =>
      api(`/orgs/${orgId}/partners/${partner.partnerId}/decision`, {
        method: 'POST',
        body: JSON.stringify({ status: 'Approved', approvedScopes, note: null }),
      }));
    if (ok) {
      setDecision(null);
      onChanged();
    }
  }

  async function issue(event: FormEvent) {
    event.preventDefault();
    setIssuedKey(null);
    await mutation.run(async () => {
      const res = await api<{ credential: Credential; apiKey: string }>(`/orgs/${orgId}/partners/${partner.partnerId}/credentials`, {
        method: 'POST',
        body: JSON.stringify({ label: label || 'default', expiresAtUtc: null }),
      });
      setIssuedKey(res.apiKey);
      setLabel('');
      return res;
    }, creds.refresh);
  }

  async function revoke(credentialId: string) {
    setConfirmRevoke(null);
    await mutation.run(() =>
      api(`/orgs/${orgId}/partners/credentials/${credentialId}/revoke`, { method: 'POST', body: '{}' }),
      creds.refresh);
  }

  async function rotate(credentialId: string) {
    setConfirmRotate(null);
    setIssuedKey(null);
    await mutation.run(async () => {
      const res = await api<{ credential: Credential; apiKey: string }>(`/orgs/${orgId}/partners/credentials/${credentialId}/rotate`, {
        method: 'POST',
        body: JSON.stringify({ label: 'rotated' }),
      });
      setIssuedKey(res.apiKey);
      return res;
    }, creds.refresh);
  }

  async function subscribe(event: FormEvent) {
    event.preventDefault();
    setIssuedSecret(null);
    await mutation.run(async () => {
      const res = await api<{ subscription: Subscription; signingSecret: string; secretVersion: number }>(
        `/orgs/${orgId}/partners/${partner.partnerId}/subscriptions`, {
        method: 'POST',
        body: JSON.stringify({ eventType, callbackUrl, isTestOnly: testOnly }),
      });
      setIssuedSecret({ secret: res.signingSecret, version: res.secretVersion });
      setSubSecrets((prev) => ({ ...prev, [res.subscription.subscriptionId]: { secret: res.signingSecret, version: res.secretVersion } }));
      setCallbackUrl('');
      return res;
    }, subs.refresh);
  }

  async function rotateSecret(subscriptionId: string) {
    setConfirmSecretRotate(null);
    await mutation.run(async () => {
      const res = await api<{ subscription: Subscription; signingSecret: string; secretVersion: number }>(
        `/orgs/${orgId}/partners/subscriptions/${subscriptionId}/secret/rotate`, { method: 'POST', body: '{}' });
      setIssuedSecret({ secret: res.signingSecret, version: res.secretVersion });
      setSubSecrets((prev) => ({ ...prev, [subscriptionId]: { secret: res.signingSecret, version: res.secretVersion } }));
      return res;
    }, subs.refresh);
  }

  async function setActive(subscriptionId: string, isActive: boolean) {
    await mutation.run(() =>
      api(`/orgs/${orgId}/partners/subscriptions/${subscriptionId}/status`, {
        method: 'POST',
        body: JSON.stringify({ isActive }),
      }), subs.refresh);
  }

  async function disable(subscriptionId: string) {
    setConfirmDisable(null);
    await setActive(subscriptionId, false);
  }

  const secretTarget = confirmSecretRotate
    ? (subs.data ?? []).find((s) => s.subscriptionId === confirmSecretRotate) ?? null
    : null;
  const disableTarget = confirmDisable
    ? (subs.data ?? []).find((s) => s.subscriptionId === confirmDisable) ?? null
    : null;

  // Re-approving a suspended/revoked partner is a reactivation, not a first
  // approval; the POST still uses the server's Approved decision.
  const approvalLabel = partner.status === 'Suspended' || partner.status === 'Revoked'
    ? t.reactivate
    : t.pt_approve;

  return (
    <div className="border-t border-[var(--border)] bg-[var(--surface-tint)] p-3">
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-2 flex flex-wrap gap-1.5">
        {partner.status === 'PendingReview' || partner.status === 'Draft' ? (
          <SecondaryButton type="button" onClick={openApprove}>{t.pt_approve}</SecondaryButton>
        ) : null}
        {partner.status === 'Suspended' || partner.status === 'Revoked' ? (
          <SecondaryButton type="button" onClick={openApprove}>{t.reactivate}</SecondaryButton>
        ) : null}
        {partner.status === 'Approved' ? (
          <SecondaryButton type="button" onClick={() => setDecision('Suspended')}>{t.suspend}</SecondaryButton>
        ) : null}
        {partner.status !== 'Revoked' ? (
          <SecondaryButton type="button" onClick={() => setDecision('Revoked')}>{t.pt_revoke}</SecondaryButton>
        ) : null}
      </div>
      {decision === 'Approved' ? (
        <Dialog title={approvalLabel} onClose={() => setDecision(null)}>
          <p className="tnum mb-3 text-sm st-mute">{partner.name} · {partner.applicationName}</p>
          <ScopeChoices
            label={t.permissions}
            scopes={scopeChoices}
            selected={approvedScopes}
            onToggle={(scope) => setApprovedScopes((prev) => toggleScope(prev, scope))}
          />
          {approvedScopes.length === 0 ? (
            <p role="alert" className="mt-2 text-xs st-err">{t.pt_noScopes}</p>
          ) : null}
          <div className="mt-4 flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
            <SecondaryButton type="button" onClick={() => setDecision(null)} disabled={mutation.busy}>{t.cancel}</SecondaryButton>
            <Button type="button" onClick={() => void approve()} disabled={mutation.busy || approvedScopes.length === 0}>{approvalLabel}</Button>
          </div>
        </Dialog>
      ) : null}
      {decision === 'Suspended' || decision === 'Revoked' ? (
        <ConfirmDialog
          title={decision === 'Suspended' ? t.suspend : t.pt_revoke}
          body={<span className="tnum flex flex-wrap items-center gap-2">{partner.name} · {partner.applicationName} <PartnerStatusChip status={decision} /></span>}
          confirmLabel={decision === 'Suspended' ? t.suspend : t.pt_revoke}
          cancelLabel={t.cancel}
          danger={decision === 'Revoked'}
          busy={mutation.busy}
          onConfirm={() => void decide(decision === 'Suspended' ? 'Suspended' : 'Revoked')}
          onCancel={() => setDecision(null)}
        />
      ) : null}
      {confirmRevoke ? (
        <ConfirmDialog
          title={t.pt_revoke}
          body={confirmRevoke}
          confirmLabel={t.pt_revoke}
          cancelLabel={t.cancel}
          danger
          busy={mutation.busy}
          onConfirm={() => void revoke(confirmRevoke)}
          onCancel={() => setConfirmRevoke(null)}
        />
      ) : null}
      {confirmRotate ? (
        <ConfirmDialog
          title={t.pt_rotate}
          body={confirmRotate}
          confirmLabel={t.pt_rotate}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void rotate(confirmRotate)}
          onCancel={() => setConfirmRotate(null)}
        />
      ) : null}
      {confirmSecretRotate ? (
        <ConfirmDialog
          title={t.pt_rotateSecret}
          body={<span className="tnum flex flex-col gap-1">
            <span>{secretTarget?.eventType ?? t.pt_subscriptions}</span>
            {secretTarget ? <span dir="ltr" className="break-all font-mono text-[0.68rem]">{secretTarget.callbackUrl}</span> : null}
            <span>{t.pt_showOnce}</span>
          </span>}
          confirmLabel={t.pt_rotateSecret}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void rotateSecret(confirmSecretRotate)}
          onCancel={() => setConfirmSecretRotate(null)}
        />
      ) : null}
      {confirmDisable ? (
        <ConfirmDialog
          title={t.pt_disable}
          body={<span className="tnum flex flex-col gap-1">
            <span>{disableTarget?.eventType ?? t.pt_subscriptions}</span>
            {disableTarget ? <span dir="ltr" className="break-all font-mono text-[0.68rem]">{disableTarget.callbackUrl}</span> : null}
          </span>}
          confirmLabel={t.pt_disable}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void disable(confirmDisable)}
          onCancel={() => setConfirmDisable(null)}
        />
      ) : null}
      {issuedKey ? (
        <SecretReveal value={issuedKey} hint={t.pt_showOnce} copyLabel={t.pt_copy} copiedLabel={t.pt_copied} />
      ) : null}
      {issuedSecret ? (
        <div className="mb-3">
          <SecretReveal value={issuedSecret.secret} hint={`${t.pt_secret} · v${issuedSecret.version} — ${t.pt_showOnce}`} copyLabel={t.pt_copy} copiedLabel={t.pt_copied} />
        </div>
      ) : null}
      <div className="mb-1.5 flex items-center gap-1.5">
        <KeyRound className="size-3.5 st-faint" aria-hidden />
        <p className="text-[0.65rem] font-bold uppercase tracking-[0.06em] st-faint">{t.pt_credentials}</p>
        <span className="tnum rounded-full bg-[var(--surface-2)] px-1.5 text-[0.62rem] font-semibold st-mute">{creds.data?.length ?? 0}</span>
      </div>
      {creds.loading ? <Skeleton lines={1} /> : creds.error ? <ErrorBox error={creds.error} onRetry={creds.refresh} /> : (creds.data ?? []).length === 0 ? (
        <p className="mb-2 text-xs st-mute">{t.empty}</p>
      ) : (
        <ul className="mb-2 flex flex-col gap-1.5">
          {(creds.data ?? []).map((c) => (
            <li key={c.credentialId} className="tnum rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs shadow-[var(--shadow-1)]">
              <span className="flex flex-wrap items-center justify-between gap-2">
                <span className="flex min-w-0 items-center gap-2">
                  <span aria-hidden className="inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-[var(--surface-2)]">
                    <KeyRound className="size-3" />
                  </span>
                  <span className="min-w-0">
                    <span className="block truncate font-mono text-xs font-semibold" dir="ltr">{c.keyPrefix}…</span>
                    <span className="block truncate text-[0.65rem] st-faint">{c.label}</span>
                  </span>
                </span>
                <span className="flex shrink-0 flex-wrap items-center gap-1">
                  {c.revokedAtUtc ? <StatusChip status="Revoked" label={t.pt_revoked} /> : null}
                  {!c.revokedAtUtc ? (
                    <>
                      <SecondaryButton type="button" onClick={() => setConfirmRotate(c.credentialId)}>{t.pt_rotate}</SecondaryButton>
                      <SecondaryButton type="button" onClick={() => setConfirmRevoke(c.credentialId)}>{t.pt_revoke}</SecondaryButton>
                    </>
                  ) : null}
                </span>
              </span>
              <span className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-[0.65rem] st-faint">
                <span dir="ltr">{t.createdOn}: {formatDateTime(c.createdAtUtc, lang)}</span>
                {c.lastUsedAtUtc ? <span dir="ltr">{t.pt_lastUsed}: {formatDateTime(c.lastUsedAtUtc, lang)}</span> : null}
                {c.expiresAtUtc ? <span dir="ltr">{t.pt_expires}: {formatDateTime(c.expiresAtUtc, lang)}</span> : null}
                {c.revokedAtUtc ? <span dir="ltr">{t.pt_revoked}: {formatDateTime(c.revokedAtUtc, lang)}</span> : null}
              </span>
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={issue} className="mb-3 flex max-w-md flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.pt_label}>
            <TextInput value={label} onChange={(e) => setLabel(e.target.value)} maxLength={100} />
          </Field>
        </div>
        <Button type="submit" disabled={mutation.busy}>{t.pt_issue}</Button>
      </form>
      <div className="mb-1.5 mt-3 flex items-center gap-1.5">
        <Webhook className="size-3.5 st-faint" aria-hidden />
        <p className="text-[0.65rem] font-bold uppercase tracking-[0.06em] st-faint">{t.pt_subscriptions}</p>
        <span className="tnum rounded-full bg-[var(--surface-2)] px-1.5 text-[0.62rem] font-semibold st-mute">{subs.data?.length ?? 0}</span>
      </div>
      {subs.loading ? <Skeleton lines={1} /> : subs.error ? <ErrorBox error={subs.error} onRetry={subs.refresh} /> : (subs.data ?? []).length === 0 ? (
        <p className="mb-2 text-xs st-mute">{t.empty}</p>
      ) : (
        <ul className="mb-2 flex flex-col gap-1.5">
          {(subs.data ?? []).map((s) => (
            <li key={s.subscriptionId} className="tnum rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs shadow-[var(--shadow-1)]">
              <span className="flex flex-wrap items-center gap-2">
                <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono text-[0.65rem] font-semibold">{s.eventType}</span>
                <span aria-hidden className="st-faint rtl:rotate-180">→</span>
                <span className="min-w-0 flex-1 break-all font-mono text-[0.65rem] st-mute" dir="ltr">{s.callbackUrl}</span>
                {s.isTestOnly ? <StatusChip status="Simulated" label={t.pt_simulated} /> : null}
                {!s.isActive ? <StatusChip status="Retired" label={t.retired} /> : null}
              </span>
              <span className="mt-1.5 flex flex-wrap gap-1.5">
                <SecondaryButton type="button" onClick={() => setConfirmSecretRotate(s.subscriptionId)}>{t.pt_rotateSecret}</SecondaryButton>
                {s.isActive
                  ? <SecondaryButton type="button" onClick={() => setConfirmDisable(s.subscriptionId)}>{t.pt_disable}</SecondaryButton>
                  : <SecondaryButton type="button" onClick={() => void setActive(s.subscriptionId, true)}>{t.pt_enable}</SecondaryButton>}
              </span>
              {subSecrets[s.subscriptionId] ? (
                <span className="mt-1.5 block break-all rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2 py-1 font-mono text-[0.68rem]" dir="ltr">
                  v{subSecrets[s.subscriptionId].version}: {subSecrets[s.subscriptionId].secret}
                </span>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={subscribe} className="grid max-w-2xl gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:grid-cols-[160px_1fr_auto] sm:items-end">
        <Field label={t.pt_event}>
          <TextInput value={eventType} onChange={(e) => setEventType(e.target.value)} maxLength={64} dir="ltr" className="tnum" />
        </Field>
        <Field label={t.pt_callback}>
          <TextInput value={callbackUrl} onChange={(e) => setCallbackUrl(e.target.value)} maxLength={1000} dir="ltr" placeholder="https://…" />
        </Field>
        <div><SecondaryButton type="submit" disabled={mutation.busy || !callbackUrl.trim()}>{t.pt_subscribe}</SecondaryButton></div>
        <label className="flex min-h-[44px] items-center gap-2 text-xs st-mute sm:col-span-3">
          <input type="checkbox" checked={testOnly} onChange={(e) => setTestOnly(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
          {t.pt_testOnly}
        </label>
      </form>
      <p className="tnum mt-1 text-xs st-faint">{t.pt_liveNote}</p>
    </div>
  );
}

function DeliveriesTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [subscriptionId, setSubscriptionId] = useState('');
  const [openId, setOpenId] = useState<string | null>(null);
  const deliveries = useApi<Delivery[]>(
    subscriptionId ? `/orgs/${orgId}/partners/subscriptions/${subscriptionId}/deliveries` : null,
  );
  const detail = useApi<{ delivery: Delivery; attempts: Attempt[] }>(
    openId ? `/orgs/${orgId}/partners/deliveries/${openId}` : null,
  );

  async function process() {
    await mutation.run(() =>
      api(`/orgs/${orgId}/partners/deliveries/process`, { method: 'POST', body: '{}' }), deliveries.refresh);
  }

  async function replay(deliveryId: string) {
    await mutation.run(() =>
      api(`/orgs/${orgId}/partners/deliveries/${deliveryId}/replay`, { method: 'POST', body: '{}' }),
      () => { deliveries.refresh(); detail.refresh(); });
  }

  return (
    <Section title={t.pt_deliveries} hint={t.pt_deliveriesHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-2 flex max-w-md flex-col gap-2 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.pt_subscriptionId}>
            <TextInput value={subscriptionId} onChange={(e) => setSubscriptionId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
          </Field>
        </div>
        <Button type="button" onClick={() => void process()} disabled={mutation.busy}>{t.pt_process}</Button>
      </div>
      {!subscriptionId.trim() ? <Empty /> : deliveries.loading ? <Skeleton lines={2} /> : deliveries.error ? <ErrorBox error={deliveries.error} onRetry={deliveries.refresh} /> : !deliveries.data || deliveries.data.length === 0 ? <Empty>{t.pt_noDeliveries}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {deliveries.data.map((d) => (
            <li key={d.deliveryId} className="overflow-hidden tnum rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
              <button
                type="button"
                onClick={() => setOpenId(openId === d.deliveryId ? null : d.deliveryId)}
                aria-expanded={openId === d.deliveryId}
                className="flex w-full flex-col gap-1 p-2.5 text-start text-xs transition-colors hover:bg-[var(--surface-tint)]"
              >
                <span className="flex flex-wrap items-center gap-2">
                  <StatusChip status={d.status} />
                  <span className="min-w-0 flex-1 break-all font-mono text-[0.68rem]" dir="ltr">{d.eventId}</span>
                  <span className="shrink-0 rounded-full bg-[var(--surface-2)] px-1.5 py-0.5 font-mono text-[0.65rem] st-mute">×{d.attemptCount}</span>
                </span>
                <span className="flex flex-wrap gap-x-3 gap-y-0.5 text-[0.65rem] st-faint">
                  <span dir="ltr">{d.eventType}</span>
                  {d.nextAttemptUtc ? <span dir="ltr">{t.pt_nextRetry}: {formatDateTime(d.nextAttemptUtc, lang)}</span> : null}
                </span>
                {d.lastError ? (
                  <span className="mt-1 block break-words rounded-[var(--r-sm)] bg-[var(--err-soft)] px-2 py-1 text-[0.68rem] text-[var(--err)]">{d.lastError}</span>
                ) : null}
              </button>
              {openId === d.deliveryId ? (
                <span className="block border-t border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
                  {detail.loading ? <Skeleton lines={2} /> : detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : !detail.data || detail.data.attempts.length === 0 ? (
                    <span className="st-mute">{t.pt_noAttempts}</span>
                  ) : (
                    <ol className="flex flex-col gap-1.5">
                      {detail.data.attempts.map((a) => (
                        <li key={a.attemptId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5">
                          <span className="flex flex-wrap items-center gap-2">
                            <span className="font-mono font-semibold" dir="ltr">#{a.attemptNumber}</span>
                            <StatusChip status={a.outcome} />
                            {a.httpStatus ? <span className="font-mono st-mute" dir="ltr">HTTP {a.httpStatus}</span> : null}
                            <span className="font-mono st-faint" dir="ltr">{a.durationMs}ms</span>
                          </span>
                          <span className="mt-0.5 flex flex-wrap gap-x-3 gap-y-0.5 text-[0.65rem] st-faint">
                            {a.failureCategory ? <span dir="ltr">{t.pt_failure}: {a.failureCategory}</span> : null}
                            <span dir="ltr">{formatDateTime(a.startedAtUtc, lang)}</span>
                          </span>
                          {a.error ? <span className="mt-1 block break-words text-[0.68rem] text-[var(--err)]">{a.error}</span> : null}
                        </li>
                      ))}
                    </ol>
                  )}
                  <span className="mt-2 block">
                    <SecondaryButton type="button" onClick={() => void replay(d.deliveryId)}>{t.pt_retry}</SecondaryButton>
                  </span>
                </span>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function ActivityTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [kind, setKind] = useState('');
  const [outcome, setOutcome] = useState('');
  const [submitted, setSubmitted] = useState<{ kind: string; outcome: string } | null>(null);
  const query = submitted
    ? `/orgs/${orgId}/partners/activity?cap=100${submitted.kind ? `&kind=${encodeURIComponent(submitted.kind)}` : ''}${submitted.outcome ? `&outcome=${encodeURIComponent(submitted.outcome)}` : ''}`
    : null;
  const list = useApi<ActivityRow[]>(query);

  return (
    <Section title={t.pt_activity} hint={t.pt_liveNote}>
      <form
        className="mb-3 flex flex-col gap-1.5 sm:flex-row sm:items-end"
        onSubmit={(e) => { e.preventDefault(); setSubmitted({ kind: kind.trim(), outcome: outcome.trim() }); }}
      >
        <div className="min-w-0 flex-1">
          <Field label={t.pt_kind}>
            <TextInput value={kind} onChange={(e) => setKind(e.target.value)} maxLength={32} dir="ltr" placeholder="auth-failure" />
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.pt_outcome}>
            <TextInput value={outcome} onChange={(e) => setOutcome(e.target.value)} maxLength={16} dir="ltr" placeholder="denied" />
          </Field>
        </div>
        <SecondaryButton type="submit">{t.search}</SecondaryButton>
      </form>
      {!submitted ? <Empty title={t.search}>{t.filters}</Empty>
        : list.loading && !list.data ? <Skeleton lines={2} />
        : list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} />
        : !list.data || list.data.length === 0 ? <Empty>{t.pt_noActivity}</Empty> : (
          <ul className="flex flex-col gap-1.5">
            {list.data.map((a) => (
              <li key={a.activityId} className="tnum rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs shadow-[var(--shadow-1)]">
                <span className="flex flex-wrap items-center gap-2">
                  <span className="rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono text-[0.65rem] font-semibold" dir="ltr">{a.kind}</span>
                  <StatusChip status={a.outcome} />
                  {a.httpStatus ? <span className="font-mono st-mute" dir="ltr">{a.httpStatus}</span> : null}
                </span>
                <span className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-[0.65rem] st-faint">
                  {a.method ? <span dir="ltr">{a.method}</span> : null}
                  {a.endpoint ? <span className="min-w-0 break-all font-mono" dir="ltr">{a.endpoint}</span> : null}
                  <span dir="ltr">{formatDateTime(a.createdAtUtc, lang)}</span>
                  {a.correlationId ? <span className="font-mono" dir="ltr">corr:{a.correlationId.slice(0, 8)}</span> : null}
                </span>
                {a.errorCategory ? <span className="mt-0.5 block text-[0.65rem] st-faint" dir="ltr">{a.errorCategory}</span> : null}
              </li>
            ))}
          </ul>
        )}
    </Section>
  );
}

function DeveloperTab() {
  const { t } = useLang();
  const [copied, setCopied] = useState<string | null>(null);
  const curl = `curl -H "X-Api-Key: dlp_example_key_do_not_use" "https://api.example.com/api/v1/partner/v1/cases?clinicId=00000000-0000-0000-0000-000000000000"`;
  const ts = `async function partnerGet<T>(url: string, key = process.env.PARTNER_API_KEY!): Promise<T> {
  for (let attempt = 0; ; attempt++) {
    const res = await fetch(url, { headers: { "X-Api-Key": key } });
    if (res.status === 429) {
      const waitMs = (Number(res.headers.get("Retry-After") ?? 60) + Math.random() * 5) * 1000;
      await new Promise((r) => setTimeout(r, Math.min(waitMs, 70000)));
      continue; // same key: the cap is per credential prefix
    }
    if (!res.ok) throw new Error(res.status + " " + (await res.text()).slice(0, 200));
    return (await res.json()) as T;
  }
}`;
  const cs = `using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
var input = $"{timestamp}.{eventId}.{sha256Hex(payload)}";
var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
// compare with CryptographicOperations.FixedTimeEquals — never ==`;
  const node = `import { createHmac, timingSafeEqual, createHash } from "node:crypto";
const seen = new Set(); // dedupe by event id (use Redis/DB in production)
app.post("/dental-webhook", express.raw({ type: "application/json" }), (req, res) => {
  const ts = req.header("X-DentalLab-Timestamp") ?? "";
  const eventId = req.header("X-DentalLab-Event") ?? "";
  const sig = (req.header("X-DentalLab-Signature") ?? "").toLowerCase();
  if (Math.abs(Date.now() / 1000 - Number(ts)) > 300) return res.sendStatus(400); // stale
  if (seen.has(eventId)) return res.sendStatus(200); // redelivery: ack, skip
  const payloadHash = createHash("sha256").update(req.body).digest("hex");
  const expect = createHmac("sha256", process.env.WEBHOOK_SECRET!)
    .update(ts + "." + eventId + "." + payloadHash).digest("hex");
  const a = Buffer.from(expect), b = Buffer.from(sig);
  if (a.length !== b.length || !timingSafeEqual(a, b)) return res.sendStatus(400);
  seen.add(eventId);
  res.sendStatus(200); // ack fast, then process req.body asynchronously
  void processEvent(JSON.parse(req.body.toString()));
});`;
  const examples: { title: string; body: string; id: string }[] = [
    { title: 'cURL — first call', body: curl, id: 'curl' },
    { title: 'TypeScript — 429-aware fetch', body: ts, id: 'ts' },
    { title: 'C# — verify signature', body: cs, id: 'cs' },
    { title: 'Node — receiver skeleton', body: node, id: 'node' },
  ];
  const tips: { title: string; body: string }[] = [
    { title: t.pt_tip1t, body: t.pt_tip1b },
    { title: t.pt_tip2t, body: t.pt_tip2b },
    { title: t.pt_tip3t, body: t.pt_tip3b },
    { title: t.pt_tip4t, body: t.pt_tip4b },
    { title: t.pt_tip5t, body: t.pt_tip5b },
    { title: t.pt_tip6t, body: t.pt_tip6b },
    { title: t.pt_tip7t, body: t.pt_tip7b },
    { title: t.pt_tip8t, body: t.pt_tip8b },
  ];
  const checklist: string[] = [t.pt_check1, t.pt_check2, t.pt_check3, t.pt_check4, t.pt_check5, t.pt_check6];
  const rows: string[] = [t.pt_tr1, t.pt_tr2, t.pt_tr3, t.pt_tr4, t.pt_tr5, t.pt_tr6, t.pt_tr7, t.pt_tr8, t.pt_tr9, t.pt_tr10];
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.pt_guideTitle} hint={t.pt_liveNote}>
        <ol className="flex flex-col gap-2 text-sm">
          {[t.pt_guideAuth, t.pt_guideScopes, t.pt_guideWebhook, t.pt_guideVerify].map((s, i) => (
            <li key={s} className="flex items-start gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
              <span aria-hidden className="inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">{i + 1}</span>
              <span className="min-w-0 pt-0.5">{s}</span>
            </li>
          ))}
        </ol>
      </Section>
      <Section title={t.pt_recipesTitle} hint="HMAC-SHA256 · X-DentalLab-Signature">
        {examples.map((ex) => (
          <div key={ex.id} className="mb-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border-strong)] bg-[var(--bg-deep)]">
            <div className="flex items-center gap-2 border-b border-[var(--border-strong)] bg-[var(--surface-2)] px-3 py-1.5">
              <Terminal className="size-3.5 st-faint" aria-hidden />
              <span className="text-[0.68rem] font-semibold st-mute">{ex.title}</span>
              <span className="ms-auto">
                <button
                  type="button"
                  onClick={() => void copyText(ex.body, () => setCopied(ex.id), () => setCopied(null))}
                  className="inline-flex items-center gap-1 rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-0.5 text-[0.68rem] font-semibold">
                  <Copy className="size-3" aria-hidden />
                  {copied === ex.id ? t.pt_copied : t.pt_copy}
                </button>
              </span>
            </div>
            <pre dir="ltr" className="max-h-64 overflow-auto whitespace-pre-wrap break-words p-3 font-mono text-[11px] leading-relaxed">{ex.body}</pre>
          </div>
        ))}
      </Section>
      <Section title={t.pt_tipsTitle} hint={t.pt_tipsHint}>
        <ul className="grid gap-1.5 md:grid-cols-2">
          {tips.map((tip, i) => (
            <li key={tip.title} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs shadow-[var(--shadow-1)]">
              <p className="flex items-center gap-2 font-semibold">
                <span aria-hidden className="inline-flex size-5 shrink-0 items-center justify-center rounded-full bg-[var(--ok-soft)] text-[0.65rem] font-bold text-[var(--ok)]">{i + 1}</span>
                <span className="min-w-0">{tip.title}</span>
              </p>
              <p className="mt-1 st-mute">{tip.body}</p>
            </li>
          ))}
        </ul>
      </Section>
      <Section title={t.pt_checkTitle} hint={t.pt_checkHint}>
        <ol className="flex flex-col gap-1.5 text-xs">
          {checklist.map((c, i) => (
            <li key={c} className="flex items-start gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
              <span aria-hidden className="mt-0.5 inline-block size-3.5 shrink-0 rounded-[4px] border-2 border-[var(--accent)]" />
              <span className="min-w-0"><span className="tnum font-semibold">{i + 1}. </span>{c}</span>
            </li>
          ))}
        </ol>
      </Section>
      <Section title={t.pt_troubleshoot} hint={t.pt_troubleshootHint}>
        <ul className="tnum flex flex-col gap-1.5 text-xs">
          {rows.map((line) => (
            <li key={line} className="flex items-start gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
              <Activity className="mt-0.5 size-3.5 shrink-0 st-faint" aria-hidden />
              <span className="min-w-0 break-words" dir="ltr">{line}</span>
            </li>
          ))}
        </ul>
        <p className="tnum mt-2 flex items-center gap-1.5 text-xs st-faint">
          <BookOpen className="size-3.5" aria-hidden />
          {t.pt_showOnce}
        </p>
      </Section>
    </div>
  );
}

function ContractsTab() {
  const { t } = useLang();
  const rows: { path: string; scope: string }[] = [
    { path: 'GET /api/v1/partner/v1/clinics', scope: t.pt_scopeCases },
    { path: 'GET /api/v1/partner/v1/cases?clinicId=…', scope: t.pt_scopeCases },
    { path: 'GET /api/v1/partner/v1/shipments/{id}', scope: t.pt_scopeShipments },
    { path: 'GET /api/v1/partner/v1/catalog/items', scope: t.pt_scopeCatalog },
  ];
  return (
    <Section title={t.pt_contracts} hint={t.pt_contractsHint}>
      <ul className="tnum flex flex-col gap-1.5 text-xs">
        {rows.map(({ path, scope }) => (
          <li key={path} className="flex flex-wrap items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 shadow-[var(--shadow-1)]">
            <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-[var(--ok-soft)] px-2 py-0.5 text-[0.62rem] font-bold uppercase tracking-[0.06em] text-[var(--ok)]">
              <Terminal className="size-3" aria-hidden />
              GET
            </span>
            <span className="min-w-0 flex-1 break-all font-mono text-[0.72rem]" dir="ltr">{path}</span>
            <span className="ms-auto shrink-0 rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono text-[0.62rem] st-mute">{scope}</span>
          </li>
        ))}
      </ul>
      <p className="tnum mt-2 text-xs st-faint">{t.pt_versionNote}</p>
    </Section>
  );
}
