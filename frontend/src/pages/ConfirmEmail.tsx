// Confirmation landing: redeems the token through the real API (single-use, hashed server-side).
// Reachable by an operator-pasted link (any environment) and by the dev-inbox helper in
// development. Never auto-signs-in: confirmation only unlocks sign-in, matching the policy.

import { useEffect, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { tx, useLang } from '../i18n/lang';
import { BackArrow, ErrorBox, Field, Skeleton, TextInput } from '../components/ui';
import { Button } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';

type State = { kind: 'busy' } | { kind: 'ok' } | { kind: 'error'; error: unknown } | { kind: 'invalid' };

// Mirror of the login OTP hint: the server enforces the real cooldown, the
// client only shows the countdown so a fast second tap reads as "wait",
// not as a broken button.
const RESEND_COOLDOWN_MS = 60_000;

// Shared panel chrome: inner blocks sit one radius step below the AuthFrame
// card, and the entrance is the only motion (opt-in, reduced-motion safe).
const panelMotion =
  'motion-safe:transition-[opacity,translate] motion-safe:duration-[var(--dur-panel)] motion-safe:ease-[var(--ease-out)] motion-safe:starting:translate-y-1 motion-safe:starting:opacity-0';

const pressable = 'motion-safe:active:scale-[0.99]';

function CheckIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2.2} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m5 12.5 4.4 4.4L19 7.4" />
    </svg>
  );
}

function AlertIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.9} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="M12 8v5" />
      <circle cx="12" cy="16.4" r="0.9" fill="currentColor" stroke="none" />
      <circle cx="12" cy="12" r="8.6" />
    </svg>
  );
}

function ChevronIcon({ className = 'h-4 w-4' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m5 8 5 5 5-5" />
    </svg>
  );
}

/** Confirmation / calm-error block: icon, one bold title, optional next step.
 * role=status|alert carries the announcement; the icon stays decorative. */
function OutcomePanel({
  tone,
  title,
  children,
}: {
  tone: 'ok' | 'err';
  title: string;
  children?: ReactNode;
}) {
  const { lang } = useLang();
  const rtlText = lang === 'fa' || lang === 'ar';
  const cls =
    tone === 'ok'
      ? { panel: 'border-[var(--ok)]/25 bg-[var(--ok-soft)]', title: 'st-ok', badge: 'border-[var(--ok)]/30 text-[var(--ok)]' }
      : { panel: 'border-[var(--err)]/25 bg-[var(--err-soft)]', title: 'st-err', badge: 'border-[var(--err)]/30 text-[var(--err)]' };
  return (
    <div
      role={tone === 'ok' ? 'status' : 'alert'}
      className={`flex flex-col items-center gap-3 rounded-[1rem] border px-4 py-6 text-center ${cls.panel} ${panelMotion}`}
    >
      <span
        aria-hidden
        className={`flex h-11 w-11 items-center justify-center rounded-full border bg-[var(--surface)] shadow-[var(--shadow-1)] ${cls.badge}`}
      >
        {tone === 'ok' ? <CheckIcon /> : <AlertIcon />}
      </span>
      <p className={`font-display text-base font-bold ${rtlText ? 'leading-[1.7]' : 'leading-snug'} ${cls.title}`}>
        {title}
      </p>
      {children ? (
        <div className={`flex w-full flex-col items-center gap-2 text-sm st-mute ${rtlText ? 'leading-7' : 'leading-6'}`}>
          {children}
        </div>
      ) : null}
    </div>
  );
}

/** Inset disclosure for the recovery form: the summary is a full-width 52px
 * row (never a tiny target) and the chevron rotation is motion-gated.
 * `defaultOpen` keeps the recovery visible after a dead or invalid link, where
 * the resend form IS the next step. */
function ResendDisclosure({ defaultOpen = false, children }: { defaultOpen?: boolean; children: ReactNode }) {
  const { t } = useLang();
  return (
    <details open={defaultOpen} className={`group rounded-[1rem] border border-[var(--border)] bg-[var(--surface-tint)] ${panelMotion}`}>
      <summary className="flex min-h-[52px] cursor-pointer list-none items-center justify-between gap-3 rounded-[1rem] px-4 py-2.5 text-sm font-semibold [&::-webkit-details-marker]:hidden">
        {t.resendConfirm}
        <ChevronIcon className="h-4 w-4 shrink-0 st-faint motion-safe:transition-transform motion-safe:duration-[var(--dur-std)] group-open:rotate-180" />
      </summary>
      <div className="border-t border-[var(--border)] px-4 py-3">{children}</div>
    </details>
  );
}

function ResendConfirmForm() {
  const { t, lang } = useLang();
  const rtlText = lang === 'fa' || lang === 'ar';
  const [email, setEmail] = useState('');
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [cooldownUntil, setCooldownUntil] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  const waitSecs = Math.max(0, Math.ceil((cooldownUntil - Date.now()) / 1000));
  const canSubmit = email.trim().length > 0 && waitSecs <= 0;

  useEffect(() => {
    if (!done || now >= cooldownUntil) return;
    const id = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(id);
  }, [done, now, cooldownUntil]);

  async function resend(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    if (!email.trim()) {
      setError(new Error(t.errValidation));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      // Always-200 endpoint: no account enumeration either way.
      await api('/auth/email/request-confirm', {
        method: 'POST',
        body: JSON.stringify({ email }),
      });
      setDone(true);
      setCooldownUntil(Date.now() + RESEND_COOLDOWN_MS);
      setNow(Date.now());
    } catch (err) {
      // The server answered (even with an error status) → anti-enumeration "sent".
      // A transport failure means we never reached the server → honest error.
      if (err instanceof ApiError) {
        setDone(true);
        setCooldownUntil(Date.now() + RESEND_COOLDOWN_MS);
        setNow(Date.now());
      } else setError(err);
    } finally {
      setBusy(false);
    }
  }

  if (done) {
    return (
      <div className={`flex flex-col gap-2 rounded-[0.875rem] border border-[var(--ok)]/25 bg-[var(--ok-soft)] px-3.5 py-3 ${panelMotion}`}>
        <p role="status" className="flex items-center gap-2 text-sm font-semibold st-ok">
          <CheckIcon className="h-4 w-4" /> {t.confirmSent}
        </p>
        <p className={`text-sm st-mute ${rtlText ? 'leading-7' : 'leading-6'}`}>
          <span className="tnum" dir="ltr">{email}</span>
        </p>
        {waitSecs > 0 ? (
          <span role="status" className="text-xs st-mute">{tx(t.resendIn, { n: waitSecs })}</span>
        ) : (
          <div>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              disabled={busy}
              className={pressable}
              onClick={() => {
                setDone(false);
                setError(null);
              }}
            >
              {t.retry}
            </Button>
          </div>
        )}
      </div>
    );
  }
  return (
    <form onSubmit={resend} className="flex flex-col gap-3">
      <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.email}>
            <TextInput
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              autoComplete="email"
              name="email"
              required
              maxLength={320}
              dir="ltr"
              enterKeyHint="send"
              autoCapitalize="none"
              autoCorrect="off"
              spellCheck={false}
              disabled={busy}
            />
          </Field>
        </div>
        <Button type="submit" disabled={busy || !canSubmit} aria-busy={busy} className={pressable}>
          {busy ? t.loading : t.send}
        </Button>
      </div>
      {waitSecs > 0 ? (
        <span role="status" className="text-sm st-mute">{tx(t.resendIn, { n: waitSecs })}</span>
      ) : null}
      {error ? <ErrorBox error={error} /> : null}
    </form>
  );
}

export function ConfirmEmailPage() {
  const { t } = useLang();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const userId = params.get('userId') ?? '';
  const token = params.get('token') ?? '';
  const [state, setState] = useState<State>({ kind: 'busy' });
  // Re-run when the deep link itself changes (pasted second link without a
  // remount); exactly one in-flight confirm per link.
  const lastKey = useRef<string | null>(null);

  useEffect(() => {
    const key = `${userId}::${token}`;
    if (lastKey.current === key) return;
    lastKey.current = key;
    if (!userId || !token) {
      setState({ kind: 'invalid' });
      return;
    }
    setState({ kind: 'busy' });
    api('/auth/email/confirm', { method: 'POST', body: JSON.stringify({ userId, token }) })
      .then(() => setState({ kind: 'ok' }))
      .catch((error: unknown) => setState({ kind: 'error', error }));
  }, [userId, token]);

  return (
    <AuthFrame title={t.confirmEmail} eyebrow={t.workspace}>
      <div className="flex flex-col gap-4">
        {state.kind === 'busy' ? (
          <div className={`flex flex-col gap-3 rounded-[1rem] border border-[var(--border)] bg-[var(--surface-tint)] p-4 ${panelMotion}`}>
            <p role="status" className="text-sm st-mute">{t.confirmBusy}</p>
            <Skeleton lines={2} />
          </div>
        ) : state.kind === 'ok' ? (
          <>
            <OutcomePanel tone="ok" title={t.actionDone}>
              <p className="max-w-[42ch]">{t.confirmSuccess}</p>
            </OutcomePanel>
            <div>
              {/* Button inside a Link swallows the click; navigate explicitly. */}
              <Button type="button" className={pressable} onClick={() => navigate('/login')}>
                {t.backToLogin} <BackArrow />
              </Button>
            </div>
          </>
        ) : state.kind === 'invalid' ? (
          <>
            <OutcomePanel tone="err" title={t.confirmInvalid} />
            <p className="text-sm st-mute">{t.confirmExpiredHint}</p>
            {/* A dead link has no next step but a fresh one: open the form. */}
            <ResendDisclosure defaultOpen>
              <div className="py-1"><ResendConfirmForm /></div>
            </ResendDisclosure>
            <div>
              <Button type="button" variant="ghost" className={pressable} onClick={() => navigate('/login')}>
                {t.backToLogin} <BackArrow />
              </Button>
            </div>
          </>
        ) : (
          <>
            <ErrorBox error={state.error} />
            <p className="text-sm st-mute">{t.confirmExpiredHint}</p>
            <ResendDisclosure defaultOpen>
              <div className="py-1"><ResendConfirmForm /></div>
            </ResendDisclosure>
            <div>
              <Button type="button" variant="ghost" className={pressable} onClick={() => navigate('/login')}>
                {t.backToLogin} <BackArrow />
              </Button>
            </div>
          </>
        )}
      </div>
    </AuthFrame>
  );
}
