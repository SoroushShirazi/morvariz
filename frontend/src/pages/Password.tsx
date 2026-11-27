// Password recovery against the real identity endpoints: request is always-200
// (no account enumeration); confirm burns a single-attempt token.

import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { ErrorBox, Field, TextInput } from '../components/ui';
import { CircleAlert, CircleCheck } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';
import { BusyLabel, GoArrow, PasswordField } from './Login';

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function isEmailValid(value: string): boolean {
  const mail = value.trim();
  return mail.length > 0 && mail.length <= 320 && EMAIL_RE.test(mail);
}

// One inset-panel language shared by every state on this page: the AuthFrame
// card is the outer shell (1.5rem radius, shadow-2), so inner blocks step down
// to a 1rem radius and shadow-1. The entrance is the only motion here and it
// is opt-in under prefers-reduced-motion (starting-style + transition).
const panelMotion =
  'motion-safe:transition-[opacity,translate] motion-safe:duration-[var(--dur-panel)] motion-safe:ease-[var(--ease-out)] motion-safe:starting:translate-y-1 motion-safe:starting:opacity-0';

// Press feedback is motion-gated too: reduced-motion users get a static button.
const pressable = 'motion-safe:active:scale-[0.99]';

const quietLink =
  'inline-flex min-h-[44px] items-center gap-1.5 text-sm font-medium text-[var(--accent-ink)] underline decoration-[var(--accent)]/40 underline-offset-4 hover:decoration-[var(--accent)] dark:text-[var(--accent)] motion-safe:transition-colors';

function CheckIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return <CircleCheck aria-hidden className={className} />;
}

function AlertIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return <CircleAlert aria-hidden className={className} />;
}

const outcomeTone = {
  ok: {
    panel: 'border-[var(--ok)]/25 bg-[var(--ok-soft)]',
    title: 'st-ok',
    badge: 'border-[var(--ok)]/30 text-[var(--ok)]',
  },
  err: {
    panel: 'border-[var(--err)]/25 bg-[var(--err-soft)]',
    title: 'st-err',
    badge: 'border-[var(--err)]/30 text-[var(--err)]',
  },
} as const;

/** Confirmation / calm-error block: icon, one bold title, optional next-step
 * body. Announcements ride on role=status|alert, so the icon stays decorative. */
function OutcomePanel({
  tone,
  title,
  children,
}: {
  tone: keyof typeof outcomeTone;
  title: string;
  children?: ReactNode;
}) {
  const { lang } = useLang();
  // Persian/Arabic need a taller leading than Latin at the same size.
  const rtlText = lang === 'fa' || lang === 'ar';
  const toneCls = outcomeTone[tone];
  return (
    <div
      role={tone === 'ok' ? 'status' : 'alert'}
      className={`flex flex-col items-center gap-3 rounded-[1rem] border px-4 py-6 text-center ${toneCls.panel} ${panelMotion}`}
    >
      <span
        aria-hidden
        className={`flex h-11 w-11 items-center justify-center rounded-full border bg-[var(--surface)] shadow-[var(--shadow-1)] ${toneCls.badge}`}
      >
        {tone === 'ok' ? <CheckIcon /> : <AlertIcon />}
      </span>
      <p className={`font-display text-base font-bold ${rtlText ? 'leading-[1.7]' : 'leading-snug'} ${toneCls.title}`}>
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

/** Identifier chip for echoed values (email, username): LTR island, no fake mono. */
function ValueChip({ children }: { children: ReactNode }) {
  return (
    <span
      dir="ltr"
      className="tnum inline-flex max-w-full items-center truncate rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 py-1 text-xs st-mute"
    >
      {children}
    </span>
  );
}

export function ForgotPasswordPage() {
  const { t } = useLang();
  const [email, setEmail] = useState('');
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [emailTouched, setEmailTouched] = useState(false);
  const formRef = useRef<HTMLFormElement | null>(null);
  const emailErrorId = useId();
  const emailOk = isEmailValid(email);
  const emailInvalid = emailTouched && !emailOk;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setEmailTouched(true);
    if (!isEmailValid(email)) {
      // Localized inline cue instead of the browser-native bubble, which speaks
      // the browser locale and cannot be styled or connected to the field.
      requestAnimationFrame(() =>
        formRef.current?.querySelector<HTMLInputElement>('input[name="email"]')
          ?.focus({ preventScroll: true }));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api('/auth/password-reset/request', {
        method: 'POST',
        body: JSON.stringify({ email: email.trim() }),
      });
      setDone(true);
    } catch (err) {
      // Transport failure only: the endpoint itself always returns 200, so a
      // caught error means the request never reached the server — stay on the
      // form with a localized error instead of a false "sent" message.
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthFrame title={t.resetPassword} eyebrow={t.workspace}>
      {done ? (
        <div className="flex flex-col gap-4">
          <OutcomePanel tone="ok" title={t.actionDone}>
            <p className="max-w-[42ch]">{t.resetLinkSent}</p>
            {/* What-next: echo the address (LTR island) so a typo is visible. */}
            <ValueChip>{email}</ValueChip>
          </OutcomePanel>
          <div className="flex flex-col gap-1 sm:flex-row sm:items-center sm:justify-between">
            <Button
              type="button"
              variant="secondary"
              disabled={busy}
              className={pressable}
              onClick={() => {
                setDone(false);
                setError(null);
              }}
            >
              {t.retry}
            </Button>
            {/* Quiet secondary action: the confirmation stays, the exit is soft. */}
            <Link to="/login" className={quietLink}>
              {t.backToLogin}
            </Link>
          </div>
        </div>
      ) : (
        <form ref={formRef} onSubmit={submit} noValidate aria-busy={busy} className="flex flex-col gap-4">
          <p className="text-sm leading-[var(--leading-body)] st-mute">{t.forgotIntro}</p>
          {error ? <ErrorBox error={error} /> : null}
          <Field label={t.email}>
            <TextInput
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              onBlur={() => setEmailTouched(true)}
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
              aria-invalid={emailInvalid}
              aria-describedby={emailInvalid ? emailErrorId : undefined}
            />
          </Field>
          {emailInvalid ? (
            <p id={emailErrorId} role="alert" className="form-feedback -mt-2" data-kind="error">
              {t.errInvalidEmail}
            </p>
          ) : null}
          <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
            <Button type="submit" disabled={busy} aria-busy={busy} className={pressable}>
              {busy ? <BusyLabel label={t.loading} /> : (<><span>{t.sendResetLink}</span> <GoArrow /></>)}
            </Button>
            <Link to="/login" className={quietLink}>
              {t.backToLogin}
            </Link>
          </div>
        </form>
      )}
    </AuthFrame>
  );
}

export function ResetPasswordPage() {
  const { t } = useLang();
  const [params] = useSearchParams();
  const email = params.get('email') ?? '';
  const token = params.get('token') ?? '';
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [confirmTouched, setConfirmTouched] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const formRef = useRef<HTMLFormElement | null>(null);
  const serverErrorRef = useRef<HTMLDivElement | null>(null);
  // Mirror the server password policy, not just its length rule (AcceptInvite
  // pattern): the full localized hint and the submit path agree with the API.
  const passwordOk =
    password.length >= 10 && /[0-9]/.test(password) && /[a-z]/.test(password) && /[A-Z]/.test(password);
  const mismatch = confirm.length > 0 && confirm !== password;
  const canSubmit = passwordOk && confirm === password;

  // A burned/expired token surfaces through the shared problem box; land focus
  // on it so the fresh-link recovery path is one keystroke away.
  useEffect(() => {
    if (error && !busy) serverErrorRef.current?.focus({ preventScroll: true });
  }, [error, busy]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setConfirmTouched(true);
    if (!canSubmit) {
      // Invalid submission is an explicit, recoverable path: keep the submit
      // available, name the problem inline and focus the field to fix.
      const selector = !passwordOk ? 'input[name="new-password"]' : 'input[name="confirm-password"]';
      formRef.current?.querySelector<HTMLInputElement>(selector)?.focus({ preventScroll: true });
      setError(new Error(mismatch ? t.passwordMismatch : t.errValidation));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api('/auth/password-reset/confirm', {
        method: 'POST',
        body: JSON.stringify({ email, token, newPassword: password }),
      });
      setDone(true);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthFrame title={t.resetPassword} eyebrow={t.workspace}>
      {!email || !token ? (
        <div className="flex flex-col gap-4">
          <OutcomePanel tone="err" title={t.resetInvalid} />
          <div>
            <Link to="/forgot-password" className={quietLink}>
              {t.sendResetLink} <GoArrow />
            </Link>
          </div>
        </div>
      ) : done ? (
        <div className="flex flex-col gap-4">
          <OutcomePanel tone="ok" title={t.actionDone}>
            <p className="max-w-[42ch]">{t.resetDone}</p>
            <ValueChip>{email}</ValueChip>
          </OutcomePanel>
          <div>
            <Button asChild className={pressable}>
              <Link to="/login">
                {t.login} <GoArrow />
              </Link>
            </Button>
          </div>
        </div>
      ) : (
        <form ref={formRef} onSubmit={submit} noValidate aria-busy={busy} className="flex flex-col gap-4">
          <p className="text-sm leading-[var(--leading-body)] st-mute">{t.resetIntro}</p>
          <PasswordField
            label={t.newPassword}
            value={password}
            onChange={setPassword}
            autoComplete="new-password"
            name="new-password"
            hint={t.passwordHint}
            required
            minLength={10}
            disabled={busy}
            invalid={confirmTouched && !passwordOk}
          />
          <Field label={t.confirmPassword}>
            <TextInput
              type="password"
              value={confirm}
              onChange={(e) => {
                setConfirm(e.target.value);
                if (!confirmTouched) setConfirmTouched(true);
              }}
              onBlur={() => setConfirmTouched(true)}
              autoComplete="new-password"
              name="confirm-password"
              required
              minLength={10}
              disabled={busy}
              aria-invalid={confirmTouched && confirm !== password}
            />
          </Field>
          {confirmTouched && mismatch && !busy ? (
            <p role="alert" className="form-feedback -mt-2" data-kind="error">
              {t.passwordMismatch}
            </p>
          ) : null}
          {error ? (
            <div ref={serverErrorRef} tabIndex={-1} className="outline-none">
              <ErrorBox error={error} />
            </div>
          ) : null}
          {/* Burned/expired token surfaces here via the server problem; the
              only recovery is a fresh link — keep that path visible. */}
          {error ? (
            <Link to="/forgot-password" className={quietLink}>
              {t.sendResetLink} <GoArrow />
            </Link>
          ) : null}
          <div>
            <Button type="submit" disabled={busy} aria-busy={busy} className={pressable}>
              {busy ? <BusyLabel label={t.loading} /> : t.resetPassword}
            </Button>
          </div>
        </form>
      )}
    </AuthFrame>
  );
}
