// Phase 10 Identity Center panels: overview, active sessions, secure email
// change, connected accounts. Every action calls a real backend endpoint;
// nothing here is display-only. Loading, error, empty and success states are
// explicit; all strings come from the locale dictionaries.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { useNavigate } from 'react-router';
import { useLang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { useApi } from '../components/useApi';
import { Button, ConfirmDialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Skeleton, StatusText, TextInput, useMutation } from '../components/ui';
import { useDeliveryCapabilities } from '../delivery/capabilities';

interface OverviewMembership {
  membershipId: string;
  orgId: string;
  orgName: string;
  roles: string[];
  status: string;
}

interface Overview {
  userName: string;
  email: string;
  emailConfirmed: boolean;
  lockedOut: boolean;
  memberships: OverviewMembership[];
  activeSessionCount: number;
  connectedProviders: string[];
}

interface SessionInfo {
  sessionId: string;
  membershipId: string;
  orgId: string;
  createdAtUtc: string;
  expiresAtUtc: string;
  revokedAtUtc: string | null;
  isCurrent: boolean;
}

interface ActivityEntry {
  id: string;
  action: string;
  resourceKind: string;
  resourceId: string;
  outcome: string;
  detail: string | null;
  reason: string | null;
  correlationId: string;
  occurredAtUtc: string;
}

function fmtWhen(iso: string, lang: string): string {
  try {
    return new Intl.DateTimeFormat(lang, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(iso));
  } catch {
    return iso;
  }
}

export function IdentityCenterPanels() {
  const { t, lang } = useLang();
  const { logout } = useAuth();
  const navigate = useNavigate();
  const overview = useApi<Overview>('/me/overview');
  const sessions = useApi<SessionInfo[]>('/me/sessions');
  const mutation = useMutation();
  const [revokedNote, setRevokedNote] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  // ACC-02: revocation is destructive and irreversible, so it always goes
  // through the shared confirm dialog and names the exact session row.
  const [confirmOne, setConfirmOne] = useState<{ id: string; isCurrent: boolean } | null>(null);
  const [confirmOthers, setConfirmOthers] = useState(false);

  async function revokeOne(id: string) {
    setRevokedNote(false);
    setNotice(null);
    const self = confirmOne?.isCurrent === true;
    setConfirmOne(null);
    const ok = await mutation.run(async () => {
      await api(`/me/sessions/${id}/revoke`, { method: 'POST' });
      await sessions.refresh();
      await overview.refresh();
      return true;
    });
    // Revoking the row this browser owns means this device is signed out; stop
    // pretending otherwise instead of leaving a dead session on screen.
    if (ok && self) {
      await logout();
      navigate('/login', { replace: true });
    }
  }

  async function revokeOthers() {
    setRevokedNote(false);
    setNotice(null);
    setConfirmOthers(false);
    await mutation.run(async () => {
      await api('/me/sessions/revoke-others', { method: 'POST' });
      await sessions.refresh();
      await overview.refresh();
      setRevokedNote(true);
    });
  }

  const live = (sessions.data ?? []).filter((s) => !s.revokedAtUtc);
  // Fail closed: without a server-marked current row the "revoke others"
  // action could take this browser down with the rest, so it stays hidden.
  const hasCurrent = live.some((s) => s.isCurrent);
  const otherCount = live.filter((s) => !s.isCurrent).length;

  return (
    <div className="flex flex-col gap-4">
      <Section title={t.identityCenter} hint={t.identityCenterHint}>
        {overview.loading ? (
          <Skeleton lines={2} />
        ) : overview.error ? (
          <ErrorBox error={overview.error} onRetry={overview.refresh} />
        ) : overview.data ? (
          <dl className="grid min-w-0 gap-2 text-sm sm:grid-cols-2">
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <dt className="eyebrow">{t.email}</dt>
              <dd className="tnum mt-1 break-all font-semibold" dir="ltr">{overview.data.email}</dd>
              <dd className="mt-1 text-xs st-mute">
                <StatusText code={overview.data.emailConfirmed ? 'Active' : 'Pending'} />
              </dd>
            </div>
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <dt className="eyebrow">{t.identitySessions}</dt>
              <dd className="tnum mt-1 text-2xl font-bold">{overview.data.activeSessionCount}</dd>
              <dd className="mt-1 text-xs st-mute">
                {overview.data.memberships.length} · {(overview.data.memberships.map((m) => m.orgName).join(', ') || '—')}
              </dd>
            </div>
          </dl>
        ) : (
          <Empty>{t.identityCenter}</Empty>
        )}
      </Section>

      <Section title={t.identitySessions}>
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {revokedNote && !mutation.error ? (
          <p role="status" className="mb-2 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">
            {t.sessionsRevoked}
          </p>
        ) : null}
        {sessions.loading ? (
          <Skeleton lines={2} />
        ) : sessions.error ? (
          <ErrorBox error={sessions.error} onRetry={sessions.refresh} />
        ) : live.length === 0 ? (
          <Empty>{t.sessionsEmpty}</Empty>
        ) : (
          <ul className="grid gap-2">
            {live.map((s) => (
              <li
                key={s.sessionId}
                className={`flex min-h-[44px] flex-wrap items-center gap-2 rounded-[var(--r-md)] border bg-[var(--surface)] px-3 py-2 text-sm ${
                  s.isCurrent ? 'border-[var(--border-strong)]' : 'border-[var(--border)]'
                }`}
              >
                <span className="min-w-0 flex-1">
                  <span className="tnum block text-xs st-mute" dir="ltr">
                    {fmtWhen(s.createdAtUtc, lang)} → {fmtWhen(s.expiresAtUtc, lang)}
                  </span>
                  {s.isCurrent ? (
                    <span className="mt-1 inline-flex">
                      <Pill tone="ok">{t.sessionCurrent}</Pill>
                    </span>
                  ) : null}
                </span>
                <SecondaryButton
                  onClick={() => setConfirmOne({ id: s.sessionId, isCurrent: s.isCurrent })}
                  disabled={mutation.busy}
                  aria-label={s.isCurrent ? `${t.revokeSession}: ${t.sessionCurrent}` : t.revokeSession}
                >
                  {t.revokeSession}
                </SecondaryButton>
              </li>
            ))}
          </ul>
        )}
        {live.length > 1 && hasCurrent ? (
          <div className="mt-2">
            <Button onClick={() => setConfirmOthers(true)} disabled={mutation.busy}>
              {t.revokeOtherSessions}
            </Button>
          </div>
        ) : null}
        {live.length > 1 && !hasCurrent ? (
          <p className="mt-2 text-xs st-mute">{t.sessionsCurrentUnknown}</p>
        ) : null}
      </Section>

      {confirmOne ? (
        <ConfirmDialog
          title={t.revokeSessionTitle}
          body={
            <span className="flex flex-col gap-1.5">
              <span className="tnum" dir="ltr">
                {(sessions.data ?? []).filter((s) => s.sessionId === confirmOne.id).map((s) =>
                  `${fmtWhen(s.createdAtUtc, lang)} → ${fmtWhen(s.expiresAtUtc, lang)}`)}
              </span>
              <span>{t.revokeSessionBody}</span>
              {confirmOne.isCurrent ? (
                <span role="alert" className="font-semibold text-[var(--warn)]">{t.revokeCurrentWarning}</span>
              ) : null}
            </span>
          }
          confirmLabel={t.revokeSession}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() => { void revokeOne(confirmOne.id); }}
          onCancel={() => setConfirmOne(null)}
        />
      ) : null}

      {confirmOthers ? (
        <ConfirmDialog
          title={t.revokeOthersTitle}
          body={
            <span className="flex flex-col gap-1.5">
              <span>{t.revokeOthersBody}</span>
              <span className="tnum text-xs st-mute">{otherCount}</span>
            </span>
          }
          confirmLabel={t.revokeOtherSessions}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() => { void revokeOthers(); }}
          onCancel={() => setConfirmOthers(false)}
        />
      ) : null}

      <EmailChangeForm onDone={(msg) => { setNotice(msg); void overview.refresh(); }} notice={notice} />

      <ActivitySection />

      <Section title={t.connectedAccountsTitle} hint={t.emailCodeHint}>
        {overview.loading ? (
          <Skeleton lines={1} />
        ) : overview.error ? (
          <ErrorBox error={overview.error} onRetry={overview.refresh} />
        ) : (overview.data?.connectedProviders.length ?? 0) === 0 ? (
          <Empty>{t.connectedAccountsBlocked}</Empty>
        ) : (
          <ul className="grid gap-2">
            {overview.data!.connectedProviders.map((p) => (
              <li key={p} className="rounded-[var(--r-md)] border border-[var(--border)] px-3 py-2 text-sm">{p}</li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function ActivitySection() {
  const { t, lang } = useLang();
  const activity = useApi<{ items: ActivityEntry[]; total: number }>('/me/activity?page=1&pageSize=10');
  return (
    <Section title={t.securityActivity} hint={t.securityActivityHint}>
      {activity.loading ? (
        <Skeleton lines={2} />
      ) : activity.error ? (
        <ErrorBox error={activity.error} onRetry={activity.refresh} />
      ) : !activity.data || activity.data.items.length === 0 ? (
        <Empty>{t.sessionsEmpty}</Empty>
      ) : (
        <ul className="grid min-w-0 gap-2">
          {activity.data.items.map((a) => (
            <li
              key={a.id}
              className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm"
            >
              <div className="flex min-h-[32px] min-w-0 flex-wrap items-center gap-2">
                <span className="tnum min-w-0 flex-1 break-all font-medium" dir="auto">{auditActionLabel(a.action, lang)}</span>
                <Pill tone={a.outcome === 'success' ? 'ok' : 'err'}>
                  {a.outcome === 'success' ? t.outcomeSuccess : t.outcomeFailure}
                </Pill>
              </div>
              <p className="tnum mt-0.5 break-all text-xs st-mute" dir="ltr">
                {fmtWhen(a.occurredAtUtc, lang)}
                {a.detail ? ` · ${a.detail}` : ''}
              </p>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function EmailChangeForm({ onDone, notice }: { onDone: (msg: string) => void; notice: string | null }) {
  const { t } = useLang();
  const { loading: capsLoading, emailAvailable } = useDeliveryCapabilities();
  const mutation = useMutation();
  const [email, setEmail] = useState('');
  const [sent, setSent] = useState(false);
  const [code, setCode] = useState('');

  // A verification code can only arrive by email; without a transport this
  // form is a dead end, so it is replaced by the reason.
  if (!capsLoading && emailAvailable === false) {
    return (
      <Section title={t.emailChangeTitle} hint={t.emailChangeHint}>
        <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
          <p className="font-semibold">{t.emailChangeUnavailable}</p>
          <p className="mt-1 text-xs leading-6 st-mute">{t.emailChangeUnavailableHint}</p>
        </div>
      </Section>
    );
  }

  async function request(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy) return;
    await mutation.run(async () => {
      await api('/me/email-change/request', {
        method: 'POST',
        body: JSON.stringify({ newEmail: email.trim() }),
      });
      setSent(true);
    });
  }

  async function verify(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy) return;
    await mutation.run(async () => {
      try {
        await api('/me/email-change/verify', {
          method: 'POST',
          body: JSON.stringify({ newEmail: email.trim(), code: code.trim() }),
        });
        setSent(false);
        setCode('');
        onDone(t.emailChangedOk);
      } catch (error) {
        // A changed address invalidates the listing the form was opened with,
        // but the verify itself may still have succeeded server-side (the
        // session revocation races the response). Re-read the overview: if the
        // address already changed, report success instead of an error.
        if (error instanceof ApiError) {
          const over = await api<{ email: string }>('/me/overview', { method: 'GET' });
          if (over.email.toLowerCase() === email.trim().toLowerCase()) {
            setSent(false);
            setCode('');
            onDone(t.emailChangedOk);
            return;
          }
        }
        throw error;
      }
    });
  }

  return (
    <Section title={t.emailChangeTitle} hint={t.emailChangeHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {notice ? (
        <p role="status" className="mb-2 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">
          {notice}
        </p>
      ) : null}
      {!sent ? (
        <form onSubmit={request} className="flex max-w-lg flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <Field label={t.email}>
            <TextInput
              type="email"
              dir="ltr"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              autoComplete="email"
              required
              maxLength={320}
              className="tnum"
            />
          </Field>
          <div className="border-t border-[var(--border)] pt-2.5">
            <Button type="submit" disabled={mutation.busy || !email.trim()}>{t.sendCode}</Button>
          </div>
        </form>
      ) : (
        <form onSubmit={verify} className="flex max-w-lg flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <p className="tnum text-xs st-mute" dir="ltr">{email.trim()}</p>
          <Field label={t.otpCodeLabel}>
            <TextInput
              inputMode="numeric"
              dir="ltr"
              value={code}
              onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
              autoComplete="one-time-code"
              required
              maxLength={6}
              className="tnum"
            />
          </Field>
          <div className="flex flex-wrap items-center gap-2 border-t border-[var(--border)] pt-2.5">
            <Button type="submit" disabled={mutation.busy || code.trim().length < 6}>{t.verifyEmailChange}</Button>
            <SecondaryButton type="button" onClick={() => { setSent(false); setCode(''); }} disabled={mutation.busy}>
              {t.editEmail}
            </SecondaryButton>
          </div>
        </form>
      )}
    </Section>
  );
}
