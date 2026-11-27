// Accept invitation (anonymous): token from the invite link + chosen credentials.
// The token is single-use; replay shows the server's invalid-or-expired problem, honestly.

import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useLang } from '../i18n/lang';
import { BackArrow, ErrorBox, Field, TextInput } from '../components/ui';
import { Button } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';
import { PasswordField } from './Login';

// Same inner-panel + motion contract as the other anonymous flows: one radius
// step below the AuthFrame card, entrance/feedback only under motion-safe.
const panelMotion =
  'motion-safe:transition-[opacity,translate] motion-safe:duration-[var(--dur-panel)] motion-safe:ease-[var(--ease-out)] motion-safe:starting:translate-y-1 motion-safe:starting:opacity-0';

const pressable = 'motion-safe:active:scale-[0.99]';

const quietLink =
  'inline-flex min-h-[44px] items-center gap-1.5 text-sm font-medium text-[var(--accent-ink)] underline decoration-[var(--accent)]/40 underline-offset-4 hover:decoration-[var(--accent)] dark:text-[var(--accent)] motion-safe:transition-colors';

function CheckIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2.2} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m5 12.5 4.4 4.4L19 7.4" />
    </svg>
  );
}

/** Confirmation block: icon + title + next step. role=status announces it. */
function OutcomePanel({ title, children }: { title: string; children?: ReactNode }) {
  const { lang } = useLang();
  const rtlText = lang === 'fa' || lang === 'ar';
  return (
    <div
      role="status"
      className={`flex flex-col items-center gap-3 rounded-[1rem] border border-[var(--ok)]/25 bg-[var(--ok-soft)] px-4 py-6 text-center ${panelMotion}`}
    >
      <span
        aria-hidden
        className="flex h-11 w-11 items-center justify-center rounded-full border border-[var(--ok)]/30 bg-[var(--surface)] text-[var(--ok)] shadow-[var(--shadow-1)]"
      >
        <CheckIcon />
      </span>
      <p className={`font-display text-base font-bold st-ok ${rtlText ? 'leading-[1.7]' : 'leading-snug'}`}>{title}</p>
      {children ? (
        <div className={`flex w-full flex-col items-center gap-2 text-sm st-mute ${rtlText ? 'leading-7' : 'leading-6'}`}>
          {children}
        </div>
      ) : null}
    </div>
  );
}

export function AcceptInvitePage() {
  const { t } = useLang();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const paramToken = params.get('token') ?? '';
  const [token, setToken] = useState(paramToken);
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);
  // Inline cues wait for interaction (blur or a submit attempt) — never yell on
  // the first keystroke or on first paint.
  const [touched, setTouched] = useState(false);
  const gateId = useId();
  const confirmMismatchId = useId();
  const confirmInputId = useId();
  const serverErrorRef = useRef<HTMLDivElement | null>(null);
  const formRef = useRef<HTMLFormElement | null>(null);
  // Mirror the server password policy, not just its length rule. The full
  // localized hint and the enabled submit path therefore agree with the API.
  const passwordOk = password.length >= 10 && /[0-9]/.test(password) && /[a-z]/.test(password) && /[A-Z]/.test(password);
  const mismatch = confirm.length > 0 && confirm !== password;
  const canSubmit = token.trim().length > 0 && userName.trim().length > 0 && passwordOk && confirm === password;
  const showGate = touched && !busy && !canSubmit;

  // The deep link is the source of truth: a pasted second invite replaces
  // the field (until the user has a success confirmation to protect).
  useEffect(() => {
    if (paramToken) setToken(paramToken);
  }, [paramToken]);

  // A burned/unknown token surfaces through the shared problem-details box;
  // land focus on it so the retry path is one keystroke away.
  useEffect(() => {
    if (error && !busy) serverErrorRef.current?.focus({ preventScroll: true });
  }, [error, busy]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy || done) return;
    // The inline gate (role=alert) carries the localized reason; no duplicate
    // banner from a client-side Error here.
    setTouched(true);
    if (!canSubmit) {
      const selector = !token.trim()
        ? 'input[name="invite-token"]'
        : !userName.trim()
          ? 'input[name="username"]'
          : !passwordOk
            ? 'input[name="new-password"]'
            : `#${CSS.escape(confirmInputId)}`;
      requestAnimationFrame(() => formRef.current?.querySelector<HTMLInputElement>(selector)?.focus({ preventScroll: true }));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api('/invitations/accept', {
        method: 'POST',
        body: JSON.stringify({ token, userName, password }),
      });
      // Confirm before leaving: the invite is single-use, so the success
      // state must be explicit — never a silent redirect.
      setDone(true);
    } catch (err) {
      // Once the client-valid fields pass, a 422 is normally a burned/unknown
      // token (or an unavailable username from Identity). Both need a concrete
      // recovery path rather than a generic field-validation lecture.
      setError(err instanceof ApiError && err.problem.status === 422 ? new Error(t.errInviteAccept) : err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthFrame title={t.invite} eyebrow={t.invitations}>
      {done ? (
        <div className="flex flex-col gap-4">
          <OutcomePanel title={t.inviteAccepted}>
            {/* Next step made concrete: this is the username to sign in with. */}
            <span className="flex flex-wrap items-center justify-center gap-2">
              <span className="text-xs st-mute">{t.userName}</span>
              <span
                dir="ltr"
                className="tnum inline-flex max-w-full items-center truncate rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 py-1 text-xs st-mute"
              >
                {userName}
              </span>
            </span>
          </OutcomePanel>
          <div>
            <Button type="button" className={pressable} onClick={() => navigate('/login', { replace: true })}>
              {t.backToLogin} <BackArrow />
            </Button>
          </div>
        </div>
      ) : (
        <form ref={formRef} onSubmit={submit} noValidate aria-busy={busy} className="flex flex-col gap-4">
          <Field label={t.inviteToken}>
            <TextInput
              value={token}
              onChange={(e) => setToken(e.target.value)}
              onBlur={() => setTouched(true)}
              autoComplete="off"
              name="invite-token"
              required
              dir="ltr"
              spellCheck={false}
              disabled={busy}
              aria-invalid={touched && !token.trim()}
              className="aria-invalid:border-[var(--err)]"
            />
          </Field>
          <Field label={t.userName}>
            <TextInput
              value={userName}
              onChange={(e) => setUserName(e.target.value)}
              onBlur={() => setTouched(true)}
              autoComplete="username"
              name="username"
              required
              disabled={busy}
              autoFocus={token.trim().length > 0}
              aria-invalid={touched && !userName.trim()}
              aria-describedby={showGate ? gateId : undefined}
              className="aria-invalid:border-[var(--err)]"
            />
          </Field>
          <PasswordField
            label={t.password}
            value={password}
            onChange={setPassword}
            autoComplete="new-password"
            name="new-password"
            hint={t.passwordHint}
            required
            minLength={10}
            disabled={busy}
            invalid={touched && !passwordOk}
            extraDescribedBy={showGate ? gateId : undefined}
          />
          <div>
            <label htmlFor={confirmInputId} className="mb-1.5 block text-[0.8125rem] font-semibold text-[var(--ink)]">
              {t.confirmPassword}
            </label>
            <TextInput
              id={confirmInputId}
              type="password"
              value={confirm}
              onChange={(e) => setConfirm(e.target.value)}
              onBlur={() => setTouched(true)}
              autoComplete="new-password"
              name="confirm-password"
              required
              minLength={10}
              disabled={busy}
              aria-invalid={touched && mismatch}
              aria-describedby={mismatch && touched ? confirmMismatchId : showGate ? gateId : undefined}
            />
            {mismatch && touched ? (
              <p id={confirmMismatchId} role="alert" className="form-feedback mt-1.5" data-kind="error">
                {t.passwordMismatch}
              </p>
            ) : null}
          </div>
          {showGate ? (
            <p id={gateId} role="alert" className="form-feedback -mt-2" data-kind="error">
              {t.errValidation}
            </p>
          ) : null}
          {error ? (
            <div ref={serverErrorRef} tabIndex={-1} className="outline-none">
              <ErrorBox error={error} />
            </div>
          ) : null}
          <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
            <Button type="submit" disabled={busy} aria-busy={busy} className={pressable}>
              {busy ? t.loading : t.confirm}
            </Button>
            {/* Quiet exit: an expired invite still needs a way back to sign-in. */}
            <Link to="/login" className={quietLink}>
              {t.backToLogin}
            </Link>
          </div>
        </form>
      )}
    </AuthFrame>
  );
}
