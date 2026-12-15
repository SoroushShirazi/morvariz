// Register: creates the account, then shows the pending-confirmation state.
// Sign-in stays rejected (generic error, no enumeration) until the email is confirmed
// via the out-of-band link (dev: operator inbox). Never auto-authenticates on register.
//
// Password rules mirror the server validator exactly (RegisterRequestValidator +
// Identity options: 10+ chars, a digit, a lowercase and an uppercase letter —
// deliberately NO symbol requirement). The live checklist below evaluates that same
// contract per keystroke, so a password the checklist accepts is never rejected
// by the server for its shape.
//
// UI notes: every control shares one 44px-min chrome with a quiet inner shadow;
// the global focus ring (index.css) stays intact. Checklist chips carry state with
// glyph + weight + fill (never color alone) and settle only under motion-safe.

import { useEffect, useId, useState } from 'react';
import type { FormEvent, InputHTMLAttributes, ReactNode } from 'react';
import { Link, useNavigate } from 'react-router';
import { Check, Circle, Eye, EyeOff } from 'lucide-react';
import { useReducedMotion } from 'motion/react';
import { api, ApiError } from '../api/client';
import { useLang } from '../i18n/lang';
import { ErrorBox, Field, FwdArrow, SecondaryButton } from '../components/ui';
import { Button } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const USERNAME_RE = /^[A-Za-z0-9._@+-]+$/;

// One shared input chrome: same 44px floor, same radius/border, one subtle inner
// shadow for depth, and a border shift on focus on top of the global focus ring.
const fieldBase =
  'block w-full min-h-[44px] rounded-[var(--r-sm)] border bg-[var(--surface)] px-3 py-2 text-sm leading-6 text-[var(--ink)] shadow-[inset_0_1px_2px_rgb(16_24_40/0.06)] placeholder:text-[var(--ink-3)] transition-[border-color,background-color,box-shadow] duration-[var(--dur-micro)] ease-[var(--ease-out)]';
const fieldQuietBorder =
  'border-[var(--border-strong)] hover:border-[var(--accent)] focus-visible:border-[var(--accent)]';
const fieldInvalidBorder =
  'border-[var(--err)] hover:border-[var(--err)] focus-visible:border-[var(--err)]';

function Input({
  invalid = false,
  className,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { invalid?: boolean }) {
  return (
    <input
      {...props}
      className={`${fieldBase} ${invalid ? fieldInvalidBorder : fieldQuietBorder} ${className ?? ''}`}
    />
  );
}

// Client mirrors of the server RegisterRequestValidator. The server stays
// authoritative (ErrorBox surfaces its verdict); these only gate the submit
// button early and drive the inline cues, so a round-trip is never wasted.
function isUserNameValid(value: string): boolean {
  const name = value.trim();
  // Mirrors ASP.NET Identity's UserValidator: letters, digits and . _ - @ +
  // only. The earlier version accepted spaces, so "Dr. Aylin Rahimi" passed the
  // client gate and came back as a server 422 with a generic message.
  return name.length >= 3 && name.length <= 100 && USERNAME_RE.test(name);
}

function isEmailValid(value: string): boolean {
  const mail = value.trim();
  return mail.length > 0 && mail.length <= 320 && EMAIL_RE.test(mail);
}

interface PasswordRules {
  length: boolean;
  digit: boolean;
  lower: boolean;
  upper: boolean;
}

function passwordRules(value: string): PasswordRules {
  return {
    length: value.length >= 10,
    digit: /[0-9]/.test(value),
    lower: /[a-z]/.test(value),
    upper: /[A-Z]/.test(value),
  };
}

function isPasswordValid(rules: PasswordRules): boolean {
  return rules.length && rules.digit && rules.lower && rules.upper;
}

/** Inline error reveal: one rAF from hidden → settled, opacity + 4px only.
 * Reduced motion skips both the offset and the animation entirely. */
function InlineReveal({
  active,
  className,
  children,
}: {
  active: boolean;
  className?: string;
  children: ReactNode;
}) {
  const reduce = useReducedMotion();
  const [shown, setShown] = useState(false);
  useEffect(() => {
    if (!active) {
      setShown(false);
      return;
    }
    if (reduce) {
      setShown(true);
      return;
    }
    const frame = requestAnimationFrame(() => setShown(true));
    return () => cancelAnimationFrame(frame);
  }, [active, reduce]);
  if (!active) return null;
  const hidden = !shown && !reduce;
  return (
    <div
      className={`motion-safe:transition-[opacity,transform] motion-safe:duration-[var(--dur-std)] motion-safe:ease-[var(--ease-out)] ${
        hidden ? 'opacity-0 motion-safe:translate-y-1' : 'translate-y-0 opacity-100'
      } ${className ?? ''}`}
    >
      {children}
    </div>
  );
}

// Resend path: the same always-200 anti-enumeration contract as the sign-in
// and confirm-email pages. A server answer (even an error status) means "sent";
// only a transport failure (we never reached the server) shows an error.
function ResendConfirmForm({ initialEmail }: { initialEmail: string }) {
  const { t } = useLang();
  const [email, setEmail] = useState(initialEmail);
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function resend(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await api('/auth/email/request-confirm', {
        method: 'POST',
        body: JSON.stringify({ email: email.trim() }),
      });
      setDone(true);
    } catch (err) {
      if (err instanceof ApiError) setDone(true);
      else setError(err);
    } finally {
      setBusy(false);
    }
  }

  if (done) {
    return <p role="status" className="py-1 text-sm leading-7 st-mute">{t.confirmSent}</p>;
  }
  return (
    <form onSubmit={(e) => void resend(e)} className="flex flex-col gap-2">
      <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.email}>
            <Input
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              autoComplete="email"
              name="email"
              required
              maxLength={320}
              dir="ltr"
            />
          </Field>
        </div>
        <Button
          type="submit"
          disabled={busy || !isEmailValid(email)}
          className="active:scale-[0.98] active:brightness-95"
        >
          {busy ? (
            <>
              <span
                aria-hidden
                className="h-4 w-4 rounded-full border-2 border-current border-t-transparent motion-safe:animate-spin"
              />
              {t.loading}
            </>
          ) : (
            t.send
          )}
        </Button>
      </div>
      {error ? <ErrorBox error={error} /> : null}
    </form>
  );
}

export function RegisterPage() {
  const { t } = useLang();
  const navigate = useNavigate();
  const [userName, setUserName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [visible, setVisible] = useState(false);
  const [touched, setTouched] = useState({ user: false, email: false, password: false });
  const [createdEmail, setCreatedEmail] = useState<string | null>(null);
  const [createdUserId, setCreatedUserId] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [helperBusy, setHelperBusy] = useState(false);
  const gateId = useId();
  const passwordInputId = useId();
  const passwordHintId = useId();
  const userNameHintId = useId();
  const checklistId = useId();

  const userOk = isUserNameValid(userName);
  const emailOk = isEmailValid(email);
  const rules = passwordRules(password);
  const passwordOk = isPasswordValid(rules);
  const canSubmit = userOk && emailOk && passwordOk && !busy;
  // The gating reason stays silent on first paint and appears once the user
  // has touched a field but the form still cannot submit — never a dead end.
  const showGate = !canSubmit && !busy && (touched.user || touched.email || touched.password);

  // Language-neutral rule tokens (LTR islands): no per-rule dictionary keys
  // exist yet (see report), so the full localized contract stays in
  // passwordHint (the list's accessible label) while each chip toggles live.
  const checklist: { key: keyof PasswordRules; token: string; met: boolean }[] = [
    { key: 'length', token: '10+', met: rules.length },
    { key: 'digit', token: '0–9', met: rules.digit },
    { key: 'lower', token: 'a–z', met: rules.lower },
    { key: 'upper', token: 'A–Z', met: rules.upper },
  ];

  async function run() {
    if (busy) return;
    setTouched({ user: true, email: true, password: true });
    if (!isUserNameValid(userName) || !isEmailValid(email) || !isPasswordValid(passwordRules(password))) return;
    setBusy(true);
    setError(null);
    try {
      const created = await api<{ userId: string }>('/auth/register', {
        method: 'POST',
        body: JSON.stringify({ userName: userName.trim(), email: email.trim(), password }),
      });
      // Stay on an explicit pending state: sign-in rejects unconfirmed accounts by
      // policy, so routing straight to login would present a confusing generic error.
      setCreatedUserId(created?.userId ?? null);
      setCreatedEmail(email.trim());
      setPassword('');
      setTouched({ user: false, email: false, password: false });
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    void run();
  }

  // Development only: the configured sender writes to the gitignored dev-inbox instead of
  // sending mail, so this fetches that local token and continues on the real confirm route.
  async function useDevInbox() {
    if (!createdUserId || helperBusy) return;
    setHelperBusy(true);
    setError(null);
    try {
      // Delivery is asynchronous (outbox + worker relay), so the first read
      // can race the write. Poll briefly for the local confirmation artifact
      // instead of failing the operator on the first 404.
      const deadline = Date.now() + 8000;
      let lastError: unknown = new Error(t.errConfirmToken);
      for (;;) {
        try {
          const info = await api<{ confirmed: boolean; token?: string | null }>(
            `/dev/confirmation/${createdUserId}`,
          );
          if (info.confirmed) {
            navigate('/confirm-email');
            return;
          }
          if (info.token) {
            navigate(`/confirm-email?userId=${encodeURIComponent(createdUserId)}&token=${encodeURIComponent(info.token)}`);
            return;
          }
          lastError = new Error(t.errConfirmToken);
        } catch (err) {
          if (!(err instanceof ApiError) || err.problem.status !== 404) throw err;
          lastError = err;
        }
        if (Date.now() >= deadline) throw lastError;
        await new Promise((resolve) => setTimeout(resolve, 300));
      }
    } catch (err) {
      setError(err);
    } finally {
      setHelperBusy(false);
    }
  }

  if (createdEmail) {
    return (
      <AuthFrame title={t.registerPending} eyebrow={t.workspace}>
        <div className="flex flex-col gap-5">
          {/* What happens next: a numbered rail, the first beat already settled. */}
          <ol className="flex flex-col gap-3">
            <li className="relative flex gap-3">
              <span
                aria-hidden
                className="relative z-10 flex h-8 w-8 shrink-0 items-center justify-center rounded-[0.65rem] bg-[var(--ok)] text-[var(--on-accent)] shadow-[var(--shadow-1)]"
              >
                <Check size={16} strokeWidth={3} />
              </span>
              <span
                aria-hidden
                className="absolute start-4 top-9 -bottom-3 w-px bg-[var(--border)]"
              />
              <div className="min-w-0 flex-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--ok-soft)] p-3.5">
                <p role="status" className="text-pretty text-sm leading-7 text-[var(--ink)]">
                  {t.registerPendingText}
                </p>
                <p className="tnum mt-1.5 break-all text-sm font-semibold leading-6 text-[var(--ink)]" dir="ltr">
                  {createdEmail}
                </p>
              </div>
            </li>
            <li className="relative flex gap-3">
              <span
                aria-hidden
                className="tnum relative z-10 flex h-8 w-8 shrink-0 items-center justify-center rounded-[0.65rem] border border-[var(--border-strong)] bg-[var(--surface)] text-xs font-bold text-[var(--ink-2)]"
              >
                2
              </span>
              <div className="min-w-0 flex-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3.5">
                <details className="group">
                  <summary className="flex min-h-[44px] cursor-pointer list-none items-center gap-2 rounded-[var(--r-sm)] text-sm font-semibold leading-6 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 [&::-webkit-details-marker]:hidden">
                    {t.resendConfirm}
                  </summary>
                  <div className="pt-2"><ResendConfirmForm initialEmail={createdEmail} /></div>
                </details>
              </div>
            </li>
          </ol>
          {import.meta.env.DEV ? (
            <div className="rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3.5">
              <p className="text-xs leading-6 st-mute">{t.devInboxNote}</p>
              <div className="mt-2">
                <Button
                  type="button"
                  variant="secondary"
                  disabled={helperBusy || !createdUserId}
                  onClick={() => void useDevInbox()}
                  className="active:scale-[0.98]"
                >
                  {helperBusy ? t.loading : t.devConfirmNow}
                </Button>
              </div>
            </div>
          ) : null}
          <InlineReveal active={!!error}>
            <ErrorBox error={error} />
          </InlineReveal>
          <div className="flex flex-wrap items-center gap-3">
            <Button
              type="button"
              onClick={() => {
                setCreatedEmail(null);
                navigate('/login', { replace: true });
              }}
              className="active:scale-[0.98] active:brightness-95"
            >
              {t.login} <FwdArrow />
            </Button>
            {/* Wrong address typed? Go back to the form with the values kept. */}
            <SecondaryButton
              type="button"
              onClick={() => {
                setCreatedEmail(null);
                setCreatedUserId(null);
                setError(null);
              }}
            >
              {t.edit}
            </SecondaryButton>
          </div>
        </div>
      </AuthFrame>
    );
  }

  return (
    <AuthFrame title={t.register} eyebrow={t.workspace}>
      <form onSubmit={submit} className="flex flex-col gap-5" aria-busy={busy || undefined}>
        <div>
          {/* The hint sits OUTSIDE Field: Field renders a wrapping <label>, so a
              hint nested in it becomes part of the input's accessible name
              ("Username Letters and digits only…") and is announced twice. */}
          <Field label={t.userName}>
            <Input
              value={userName}
              onChange={(e) => setUserName(e.target.value)}
              onBlur={() => setTouched((prev) => ({ ...prev, user: true }))}
              autoComplete="username"
              name="username"
              required
              minLength={3}
              maxLength={100}
              dir="ltr"
              invalid={touched.user && !userOk}
              aria-invalid={touched.user && !userOk}
              aria-describedby={userNameHintId}
            />
          </Field>
          <p
            id={userNameHintId}
            className="mt-1.5 text-xs leading-6"
            style={{ color: touched.user && !userOk ? 'var(--err)' : 'var(--ink-3)' }}
          >
            {t.userNameHint}
          </p>
        </div>
        <Field label={t.email}>
          <Input
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            onBlur={() => setTouched((prev) => ({ ...prev, email: true }))}
            autoComplete="email"
            name="email"
            required
            maxLength={320}
            dir="ltr"
            invalid={touched.email && !emailOk}
            aria-invalid={touched.email && !emailOk}
          />
        </Field>
        <div>
          <label htmlFor={passwordInputId} className="mb-1.5 block text-[0.8125rem] font-semibold leading-6">
            {t.password}
          </label>
          <span className="relative block">
            <Input
              id={passwordInputId}
              type={visible ? 'text' : 'password'}
              value={password}
              onChange={(e) => {
                setPassword(e.target.value);
                setTouched((prev) => (prev.password ? prev : { ...prev, password: true }));
              }}
              onBlur={() => setTouched((prev) => ({ ...prev, password: true }))}
              autoComplete="new-password"
              name="new-password"
              required
              minLength={10}
              disabled={busy}
              invalid={touched.password && !passwordOk}
              aria-invalid={touched.password && !passwordOk}
              aria-describedby={`${passwordHintId} ${checklistId}`}
              className="pe-14"
            />
            <Button
              type="button"
              variant="ghost"
              size="icon"
              aria-label={visible ? t.hidePassword : t.showPassword}
              aria-pressed={visible}
              disabled={busy}
              onClick={() => setVisible((v) => !v)}
              className="absolute end-0.5 top-1/2 -translate-y-1/2 rounded-[var(--r-sm)] text-[var(--accent-ink)]! hover:bg-[var(--accent-soft)]! hover:text-[var(--accent-ink)]! dark:text-[var(--accent)]!"
            >
              {visible ? <EyeOff aria-hidden /> : <Eye aria-hidden />}
            </Button>
          </span>
          <p id={passwordHintId} className="mt-1.5 max-w-[54ch] text-pretty text-xs leading-6 st-faint">
            {t.passwordHint}
          </p>
          {/* Live checklist: each rule settles as typed. State never rides on
              color alone — glyph shape, weight and fill all move together. */}
          <ul
            id={checklistId}
            aria-label={t.passwordHint}
            aria-live="polite"
            className="mt-2 grid grid-cols-2 gap-1.5 sm:grid-cols-4"
          >
            {checklist.map((item) => (
              <li
                key={item.key}
                className={`tnum flex min-h-[38px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border px-2.5 text-xs tracking-normal motion-safe:transition-[background-color,border-color,color,box-shadow] motion-safe:duration-[var(--dur-std)] motion-safe:ease-[var(--ease-out)] ${
                  item.met
                    ? 'border-[var(--ok)] bg-[var(--ok-soft)] font-semibold st-ok'
                    : 'border-[var(--border)] bg-[var(--surface-tint)] font-medium st-mute'
                }`}
              >
                <span
                  aria-hidden
                  className={`inline-flex shrink-0 items-center justify-center motion-safe:transition-transform motion-safe:duration-[var(--dur-std)] motion-safe:ease-[var(--ease-spring)] ${
                    item.met ? 'scale-110' : 'scale-100'
                  }`}
                >
                  {item.met ? <Check size={14} strokeWidth={2.75} /> : <Circle size={13} strokeWidth={2} />}
                </span>
                <span dir="ltr">{item.token}</span>
                <span className="sr-only">{item.met ? t.yes : t.no}</span>
              </li>
            ))}
          </ul>
        </div>
        <InlineReveal active={!!error}>
          <ErrorBox error={error} onRetry={() => void run()} />
        </InlineReveal>
        <div className="flex flex-col gap-2">
          <Button
            type="submit"
            disabled={!canSubmit}
            aria-describedby={showGate ? gateId : undefined}
            className="w-full justify-center active:scale-[0.98] active:brightness-95"
          >
            {busy ? (
              <>
                <span
                  aria-hidden
                  className="h-4 w-4 rounded-full border-2 border-current border-t-transparent motion-safe:animate-spin"
                />
                {t.loading}
              </>
            ) : (
              <>
                {t.register} <FwdArrow />
              </>
            )}
          </Button>
          <InlineReveal active={showGate}>
            <p id={gateId} role="alert" className="form-feedback" data-kind="error">
              {t.errValidation}
            </p>
          </InlineReveal>
          <Link
            to="/login"
            className="inline-flex min-h-[44px] items-center self-start text-sm font-medium text-[var(--ink-2)] underline underline-offset-4 transition-colors hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
          >
            {t.login}
          </Link>
        </div>
      </form>
    </AuthFrame>
  );
}
