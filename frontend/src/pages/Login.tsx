// Login: credentials → (a) full/memberless session → next/gate, or (b) membership list →
// pick org → login again with the SAME in-memory password + orgId.
// The password never leaves this component (no persistence, no logs).

import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent, KeyboardEvent as ReactKeyboardEvent, ReactNode } from 'react';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router';
import { motion, useReducedMotion } from 'motion/react';
import { ArrowRight, ArrowUp, ChevronDown, Eye, EyeOff, LoaderCircle } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { safeNext } from '../auth/gate';
import { savePendingRegistration } from '../auth/pendingRegistration';
import { tx, useLang } from '../i18n/lang';
import { ErrorBox, Field, TextInput } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';
import type { MembershipSummary } from '../api/client';

// Sign-in fields: the shared TextInput supplies the base border, so these
// utilities add an explicit keyboard focus ring (the base has none) and
// strengthen the invalid state (border + soft tint). Focus stays on the house
// timing family; invalid keeps precedence via `!`. Logical-offset ring keeps
// the halo on-surface in both LTR and RTL. `!` wins over the base border.
const fieldTone =
  'min-h-[48px] rounded-[0.625rem] border-[#7f96ad]! text-[16px] shadow-none transition-[border-color,box-shadow,background-color] duration-[var(--dur-std)] ease-[var(--ease-out)] focus-visible:border-[var(--accent)]! focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[rgb(29_82_222/0.14)] aria-[invalid=true]:border-[var(--err)]! aria-[invalid=true]:bg-[var(--err-soft)] aria-[invalid=true]:focus:border-[var(--err)]! aria-[invalid=true]:focus:ring-[rgb(176_50_64/0.14)]!';

/** Directional "go" arrow for auth primaries: one lucide glyph, mirrored in
 *  RTL via the logical variant. Decorative (aria-hidden) — the label names
 *  the action, so button accessible names are unchanged. */
export function GoArrow({ className = 'h-4 w-4' }: { className?: string }) {
  return <ArrowRight aria-hidden className={`shrink-0 rtl:rotate-180 ${className}`} />;
}

/** Busy button content: a calm transform-only spinner beside the loading
 *  label. The icon is decorative; the accessible name stays exactly `label`. */
export function BusyLabel({ label, action }: { label: string; action?: string }) {
  return (
    <span className="inline-flex items-center gap-2">
      <LoaderCircle aria-hidden className="h-4 w-4 motion-safe:animate-spin motion-reduce:animate-none" />
      <span>{action ?? label}</span>
      {action ? <span className="sr-only"> — {label}</span> : null}
    </span>
  );
}

/** Motion-safe entrance for server feedback: a short, calm slide from above.
 *  Reduced-motion users get the banner in place with no transform. */
function SlideIn({ children }: { children: ReactNode }) {
  const reduce = useReducedMotion();
  return (
    <motion.div
      initial={reduce ? false : { opacity: 0, y: -6 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: reduce ? 0 : 0.24, ease: [0.2, 0.7, 0.3, 1] }}
    >
      {children}
    </motion.div>
  );
}

/** Sign-in method switch: segmented rail with one sliding indicator. The
 *  indicator moves by measured layout (FLIP), so RTL mirrors by itself; the
 *  keyboard contract is the same as the shared SegmentedControl (roving
 *  tabindex + arrows/Home/End). Reduced motion → instant swap. */
function MethodTabs({
  value,
  onChange,
  disabled,
  baseId,
}: {
  value: 'email' | 'mobile' | 'code';
  onChange: (value: 'email' | 'mobile' | 'code') => void;
  disabled?: boolean;
  baseId: string;
}) {
  const { t, dir } = useLang();
  const reduce = useReducedMotion();
  const options = [
    { value: 'email' as const, label: t.authTabPassword },
    { value: 'mobile' as const, label: t.authTabSms },
    { value: 'code' as const, label: t.authTabEmailCode },
  ];
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  function focusAt(index: number) {
    const at = (index + options.length) % options.length;
    refs.current[at]?.focus();
    const next = options[at];
    if (next && next.value !== value) onChange(next.value);
  }
  function onKeyDown(event: ReactKeyboardEvent<HTMLDivElement>) {
    const current = options.findIndex((o) => o.value === value);
    // Derive the origin from the focused tab, not from React state: rapid
    // arrow presses can arrive before the state update re-renders, and the
    // stale `value` would otherwise pin the selection to the same tab.
    const focused = refs.current.findIndex((el) => el === document.activeElement);
    const from = focused >= 0 ? focused : current;
    const rtl = dir === 'rtl';
    if (event.key === 'ArrowRight') { event.preventDefault(); focusAt(from + (rtl ? -1 : 1)); }
    else if (event.key === 'ArrowLeft') { event.preventDefault(); focusAt(from + (rtl ? 1 : -1)); }
    else if (event.key === 'Home') { event.preventDefault(); focusAt(0); }
    else if (event.key === 'End') { event.preventDefault(); focusAt(options.length - 1); }
  }
  return (
    <div
      role="tablist"
      aria-label={t.authMethodLabel}
      onKeyDown={onKeyDown}
      className="relative flex gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1"
    >
      {options.map((o, i) => {
        const selected = value === o.value;
        return (
          <button
            key={o.value}
            ref={(el) => { refs.current[i] = el; }}
            type="button"
            role="tab"
            id={`${baseId}-tab-${o.value}`}
            aria-controls={`${baseId}-panel-${o.value}`}
            aria-selected={selected}
            tabIndex={selected ? 0 : -1}
            disabled={disabled}
            onClick={() => { if (!selected) onChange(o.value); }}
            className={`relative flex min-h-[44px] min-w-0 flex-1 items-center justify-center rounded-[var(--r-pill)] px-1.5 py-1.5 text-center text-[0.75rem] font-semibold leading-tight outline-none transition-colors duration-[var(--dur-std)] ease-[var(--ease-out)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--surface-tint)] disabled:cursor-not-allowed disabled:opacity-50 sm:px-2.5 sm:text-[0.8rem] ${
              selected
                ? 'text-[var(--accent-ink)] dark:text-[var(--accent)]'
                : 'text-[var(--ink-2)] hover:text-[var(--ink)]'
            }`}
          >
            {selected ? (
              <motion.span
                aria-hidden
                layoutId="auth-method-indicator"
                className="absolute inset-0 rounded-[var(--r-pill)] bg-[var(--surface)] shadow-[var(--shadow-1)] ring-1 ring-[var(--border)]"
                transition={reduce ? { duration: 0 } : { type: 'spring', stiffness: 420, damping: 34 }}
              />
            ) : null}
            <span className="relative min-w-0 text-balance">{o.label}</span>
          </button>
        );
      })}
    </div>
  );
}

export function PasswordField({
  label,
  value,
  onChange,
  autoComplete,
  name,
  required,
  minLength,
  disabled,
  invalid,
  extraDescribedBy,
  hint,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  autoComplete: string;
  name?: string;
  required?: boolean;
  minLength?: number;
  disabled?: boolean;
  invalid?: boolean;
  extraDescribedBy?: string;
  /**
   * Password policy copy. Only pass this where the user is *creating* a
   * password (register, invite acceptance, reset). Sign-in must not print the
   * policy: it is noise, and it tells an attacker the exact rule set.
   */
  hint?: string;
}) {
  const { t } = useLang();
  const [visible, setVisible] = useState(false);
  // Caps-Lock state is derived from the keyboard modifier only (never stored,
  // never the password itself). The badge names the physical key — a
  // language-neutral key name, not translated copy (see file report).
  const [capsOn, setCapsOn] = useState(false);
  const inputId = useId();
  const hintId = useId();
  const capsId = useId();
  function checkCaps(event: ReactKeyboardEvent<HTMLInputElement>) {
    try {
      setCapsOn(event.nativeEvent.getModifierState?.('CapsLock') ?? false);
    } catch {
      setCapsOn(false);
    }
  }
  const describedBy = [hint ? hintId : null, capsOn ? capsId : null, extraDescribedBy]
    .filter(Boolean)
    .join(' ');
  // Native <label> association (not aria-labelledby): the toggle stays outside
  // the label so activating it never focuses the input.
  return (
    <div>
      <label htmlFor={inputId} className="mb-1.5 block text-[0.8125rem] font-semibold text-[var(--ink)]">
        {label}
      </label>
      <span className="relative block">
        <TextInput
          id={inputId}
          type={visible ? 'text' : 'password'}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          onKeyDown={checkCaps}
          onKeyUp={checkCaps}
          onBlur={() => setCapsOn(false)}
          autoComplete={autoComplete}
          name={name}
          required={required}
          minLength={minLength}
          disabled={disabled}
          aria-invalid={invalid}
          aria-describedby={describedBy}
          enterKeyHint="go"
          className={`pe-12 ${fieldTone}`}
        />
        <button
          type="button"
          aria-label={visible ? t.hidePassword : t.showPassword}
          aria-pressed={visible}
          disabled={disabled}
          onClick={() => setVisible((v) => !v)}
          className="absolute inset-y-0 end-1 flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] text-xs font-semibold text-[var(--ink-2)] outline-none transition-colors duration-[var(--dur-std)] ease-[var(--ease-out)] hover:bg-[var(--surface-tint)] hover:text-[var(--accent-ink)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--surface)] disabled:opacity-50 dark:hover:text-[var(--accent)]"
        >
          {visible ? (
            <EyeOff aria-hidden className="h-5 w-5" />
          ) : (
            <Eye aria-hidden className="h-5 w-5" />
          )}
        </button>
      </span>
      {capsOn ? (
        <span
          id={capsId}
          role="status"
          className="mt-1.5 inline-flex items-center gap-1.5 rounded-[var(--r-pill)] bg-[var(--warn-soft)] px-2 py-0.5 text-[0.7rem] font-semibold st-warn"
        >
          <ArrowUp aria-hidden className="h-3.5 w-3.5" />
          <span lang="en" className="tnum">Caps Lock</span>
        </span>
      ) : null}
      {hint ? (
        <span id={hintId} className="mt-1 block text-xs leading-[var(--leading-body)] st-faint">
          {hint}
        </span>
      ) : null}
    </div>
  );
}

// M37: email-code sign-in. Same interaction contract as the mobile OTP form
// (touched-gated inline cues, single paste-friendly code field, resend
// cooldown as a hint) but single-channel: the verified code IS the email
// ownership proof, so no national-code binding step exists here.
function EmailCodeForm({
  busy, setBusy, error, setError, onSelection, onDone, active, onUsePassword,
}: {
  busy: boolean;
  setBusy: (b: boolean) => void;
  error: unknown;
  setError: (e: unknown) => void;
  onSelection: (m: MembershipSummary[], creds: { email: string; code: string }) => void;
  onDone: () => void;
  active: boolean;
  onUsePassword: () => void;
}) {
  const { t } = useLang();
  const { loginWithEmailOtp } = useAuth();
  const [email, setEmail] = useState('');
  const [code, setCode] = useState('');
  const [sent, setSent] = useState(false);
  const [emailUnavailable, setEmailUnavailable] = useState(false);
  const [cooldownUntil, setCooldownUntil] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  const [emailTouched, setEmailTouched] = useState(false);
  const [codeTouched, setCodeTouched] = useState(false);
  const requestFormRef = useRef<HTMLFormElement | null>(null);
  const verifyFormRef = useRef<HTMLFormElement | null>(null);
  const prevSentRef = useRef(false);
  const reqHintId = useId();

  useEffect(() => {
    if (!sent || cooldownUntil <= 0) return;
    if (Date.now() >= cooldownUntil) return;
    const id = window.setInterval(() => {
      setNow(Date.now());
      if (Date.now() >= cooldownUntil) window.clearInterval(id);
    }, 1000);
    return () => window.clearInterval(id);
  }, [sent, cooldownUntil]);
  const waitSecs = Math.max(0, Math.ceil((cooldownUntil - now) / 1000));

  useEffect(() => {
    if (sent && !prevSentRef.current) {
      prevSentRef.current = true;
      verifyFormRef.current?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
    } else if (!sent && prevSentRef.current) {
      prevSentRef.current = false;
      requestFormRef.current?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
    }
  }, [sent]);

  useEffect(() => {
    if (!error || busy || !active) return;
    const scope = sent ? verifyFormRef.current : requestFormRef.current;
    scope?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
  }, [error, busy, sent, active]);

  async function doRequest() {
    if (busy) return;
    setEmailTouched(true);
    const address = email.trim();
    if (!address) return;
    setBusy(true);
    setError(null);
    setEmailUnavailable(false);
    try {
      await api('/auth/email-otp/request', {
        method: 'POST',
        body: JSON.stringify({ email: address, purpose: 'email-login' }),
      });
      setSent(true);
      setCode('');
      setCodeTouched(false);
      setCooldownUntil(Date.now() + 60_000);
      setNow(Date.now());
    } catch (err) {
      if (err instanceof ApiError && err.problem?.code === 'dependency-unavailable') {
        setEmailUnavailable(true);
      } else {
        setError(err);
      }
    } finally {
      setBusy(false);
    }
  }

  function onRequestSubmit(event: FormEvent) {
    event.preventDefault();
    void doRequest();
  }

  async function doVerify() {
    if (busy) return;
    setCodeTouched(true);
    if (code.trim().length < 4) return;
    setBusy(true);
    setError(null);
    try {
      const data = await loginWithEmailOtp(email.trim(), code.trim());
      if (data.requiresSelection && data.memberships.length > 1) {
        onSelection(data.memberships, { email: email.trim(), code: code.trim() });
        return;
      }
      onDone();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  function onVerifySubmit(event: FormEvent) {
    event.preventDefault();
    void doVerify();
  }

  const requestInvalid = emailTouched && !email.trim();
  const codeInvalid = codeTouched && code.trim().length < 4;

  if (!sent) {
    return (
      <form ref={requestFormRef} onSubmit={onRequestSubmit} noValidate aria-busy={busy} className="flex flex-col gap-4">
        <p id={reqHintId} className="text-xs leading-[var(--leading-body)] st-faint">{t.emailCodeHint}</p>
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
            aria-invalid={requestInvalid}
            aria-describedby={reqHintId}
            className={fieldTone}
          />
        </Field>
        {requestInvalid && !busy ? (
          <p role="alert" className="form-feedback -mt-2" data-kind="error">
            {t.errValidation}
          </p>
        ) : null}
        {emailUnavailable ? (
          <div role="alert" className="rounded-[var(--r-md)] border border-[var(--warn)]/30 bg-[var(--warn-soft)] p-3 text-sm st-warn">
            <p className="leading-[var(--leading-body)]">{t.emailCodeUnavailable}</p>
            <button
              type="button"
              onClick={onUsePassword}
              className="mt-1 inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] font-semibold underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2"
            >
              {t.usePasswordInstead}
            </button>
          </div>
        ) : error ? <SlideIn><ErrorBox error={error} onRetry={() => void doRequest()} /></SlideIn> : null}
        <PrimaryButton
          type="submit"
          size="lg"
          className="w-full motion-safe:active:scale-[0.99]"
          disabled={busy || !email.trim() || emailUnavailable}
          aria-busy={busy}
        >
          {busy ? <BusyLabel label={t.loading} action={t.sendCode} /> : (<><span>{t.sendCode}</span> <GoArrow /></>)}
        </PrimaryButton>
      </form>
    );
  }

  return (
    <form ref={verifyFormRef} onSubmit={onVerifySubmit} noValidate aria-busy={busy} className="flex flex-col gap-4">
      <p className="text-xs leading-[var(--leading-body)] st-mute" dir="ltr">{email.trim()}</p>
      <Field label={t.otpCodeLabel}>
        <TextInput
          value={code}
          onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
          onBlur={() => setCodeTouched(true)}
          autoComplete="one-time-code"
          name="one-time-code"
          required
          inputMode="numeric"
          enterKeyHint="go"
          dir="ltr"
          maxLength={6}
          minLength={4}
          placeholder="······"
          disabled={busy}
          aria-invalid={codeInvalid}
          className={`tnum text-center text-lg font-semibold ${fieldTone}`}
        />
      </Field>
      <p className="text-xs leading-[var(--leading-body)] st-mute">{t.otpSentNote}</p>
      {codeInvalid && !busy ? (
        <p role="alert" className="form-feedback -mt-2" data-kind="error">
          {t.errValidation}
        </p>
      ) : null}
      {error ? <SlideIn><ErrorBox error={error} onRetry={() => void doVerify()} /></SlideIn> : null}
      <PrimaryButton
        type="submit"
        size="lg"
        className="w-full motion-safe:active:scale-[0.99]"
        disabled={busy || code.trim().length < 4}
        aria-busy={busy}
      >
        {busy ? <BusyLabel label={t.loading} action={t.verifyAndLogin} /> : (<><span>{t.verifyAndLogin}</span> <GoArrow /></>)}
      </PrimaryButton>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        {waitSecs > 0 ? (
          <span role="status" className="text-sm st-mute">{tx(t.resendIn, { n: waitSecs })}</span>
        ) : (
          <button
            type="button"
            disabled={busy}
            onClick={() => void doRequest()}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] text-sm font-medium text-[var(--accent-ink)] outline-none transition-colors duration-[var(--dur-std)] hover:underline hover:underline-offset-4 focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:underline focus-visible:underline-offset-4 disabled:opacity-50 dark:text-[var(--accent)]"
          >
            {busy ? t.loading : t.resendCode}
          </button>
        )}
        <button
          type="button"
          disabled={busy}
          onClick={() => {
            setSent(false);
            setError(null);
          }}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] text-sm font-medium text-[var(--ink-2)] outline-none transition-colors duration-[var(--dur-std)] hover:text-[var(--ink)] hover:underline hover:underline-offset-4 focus-visible:text-[var(--ink)] focus-visible:underline focus-visible:underline-offset-4 focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 disabled:opacity-50"
        >
          {t.editEmail}
        </button>
      </div>
    </form>
  );
}

// M36: mobile + national-code + OTP sign-in. Server is authoritative for cooldown,
// expiry and attempts; the client only mirrors the 60s resend window as a hint.
// No success is ever claimed without reaching the server (fail-closed like
// the email resend flow).
function OtpLoginForm({
  busy, setBusy, error, setError, onSelection, onDone, active,
}: {
  busy: boolean;
  setBusy: (b: boolean) => void;
  error: unknown;
  setError: (e: unknown) => void;
  onSelection: (m: MembershipSummary[], creds: { mobile: string; nationalCode: string; code: string }) => void;
  onDone: () => void;
  active: boolean;
}) {
  const { t } = useLang();
  const { loginWithOtp } = useAuth();
  const [mobile, setMobile] = useState('');
  const [nationalCode, setNationalCode] = useState('');
  const [code, setCode] = useState('');
  const [sent, setSent] = useState(false);
  const [cooldownUntil, setCooldownUntil] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  // Inline cues stay silent until interaction: blur or a submit attempt marks
  // the step touched, so nothing yells on the first keystroke (Register pattern).
  const [requestTouched, setRequestTouched] = useState(false);
  const [codeTouched, setCodeTouched] = useState(false);
  const requestFormRef = useRef<HTMLFormElement | null>(null);
  const verifyFormRef = useRef<HTMLFormElement | null>(null);
  const prevSentRef = useRef(false);
  const reqHintId = useId();

  // Countdown ticker: keyed on the window only, never on the tick itself, so
  // the interval is created once per request instead of every second.
  useEffect(() => {
    if (!sent || cooldownUntil <= 0) return;
    if (Date.now() >= cooldownUntil) return;
    const id = window.setInterval(() => {
      setNow(Date.now());
      if (Date.now() >= cooldownUntil) window.clearInterval(id);
    }, 1000);
    return () => window.clearInterval(id);
  }, [sent, cooldownUntil]);
  const waitSecs = Math.max(0, Math.ceil((cooldownUntil - now) / 1000));

  // Focus follows the step: code field once the code is sent, mobile field
  // when the user goes back to edit the number.
  useEffect(() => {
    if (sent && !prevSentRef.current) {
      prevSentRef.current = true;
      verifyFormRef.current?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
    } else if (!sent && prevSentRef.current) {
      prevSentRef.current = false;
      requestFormRef.current?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
    }
  }, [sent]);

  // After a server failure the shared ErrorBox announces via role=alert; move
  // focus into the visible step's input so keyboard users can retry at once.
  // Guarded by `active`: the sibling email panel shares the same error slot.
  useEffect(() => {
    if (!error || busy || !active) return;
    const scope = sent ? verifyFormRef.current : requestFormRef.current;
    scope?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
  }, [error, busy, sent, active]);

  async function doRequest() {
    if (busy) return;
    setRequestTouched(true);
    const m = mobile.trim();
    const n = nationalCode.trim();
    if (!m || !n) return;
    setBusy(true);
    setError(null);
    try {
      await api('/auth/otp/request', {
        method: 'POST',
        body: JSON.stringify({ mobile: m, nationalCode: n, purpose: 'login' }),
      });
      setSent(true);
      setCode('');
      setCodeTouched(false);
      // UX hint only — the server enforces the real cooldown (409 on early resend).
      setCooldownUntil(Date.now() + 60_000);
      setNow(Date.now());
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  function onRequestSubmit(event: FormEvent) {
    event.preventDefault();
    void doRequest();
  }

  async function doVerify() {
    if (busy) return;
    setCodeTouched(true);
    if (code.trim().length < 4) return;
    setBusy(true);
    setError(null);
    try {
      const data = await loginWithOtp(mobile.trim(), nationalCode.trim(), code.trim());
      if (data.requiresSelection && data.memberships.length > 1) {
        onSelection(data.memberships, { mobile: mobile.trim(), nationalCode: nationalCode.trim(), code: code.trim() });
        return;
      }
      onDone();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  function onVerifySubmit(event: FormEvent) {
    event.preventDefault();
    void doVerify();
  }

  const requestInvalid = requestTouched && (!mobile.trim() || !nationalCode.trim());
  const codeInvalid = codeTouched && code.trim().length < 4;

  if (!sent) {
    return (
      <form ref={requestFormRef} onSubmit={onRequestSubmit} noValidate aria-busy={busy} className="flex flex-col gap-4">
        <p id={reqHintId} className="text-xs leading-[var(--leading-body)] st-faint">{t.otpRequestHint}</p>
        <Field label={t.mobileNumber}>
          <TextInput
            value={mobile}
            onChange={(e) => setMobile(e.target.value)}
            onBlur={() => setRequestTouched(true)}
            autoComplete="tel"
            name="mobile"
            required
            inputMode="tel"
            enterKeyHint="next"
            dir="ltr"
            placeholder="0912…"
            disabled={busy}
            aria-invalid={requestTouched && !mobile.trim()}
            aria-describedby={reqHintId}
            className={fieldTone}
          />
        </Field>
        <Field label={t.nationalCode}>
          <TextInput
            value={nationalCode}
            onChange={(e) => setNationalCode(e.target.value.replace(/\D/g, '').slice(0, 10))}
            onBlur={() => setRequestTouched(true)}
            autoComplete="off"
            name="national-code"
            required
            inputMode="numeric"
            enterKeyHint="next"
            dir="ltr"
            maxLength={10}
            disabled={busy}
            aria-invalid={requestTouched && !nationalCode.trim()}
            aria-describedby={reqHintId}
            className={fieldTone}
          />
        </Field>
        {requestInvalid && !busy ? (
          <p role="alert" className="form-feedback -mt-2" data-kind="error">
            {t.errValidation}
          </p>
        ) : null}
        {error ? <SlideIn><ErrorBox error={error} onRetry={() => void doRequest()} /></SlideIn> : null}
        <PrimaryButton
          type="submit"
          size="lg"
          className="w-full motion-safe:active:scale-[0.99]"
          disabled={busy || !mobile.trim() || !nationalCode.trim()}
          aria-busy={busy}
        >
          {busy ? <BusyLabel label={t.loading} action={t.sendCode} /> : (<><span>{t.sendCode}</span> <GoArrow /></>)}
        </PrimaryButton>
      </form>
    );
  }

  return (
    <form ref={verifyFormRef} onSubmit={onVerifySubmit} noValidate aria-busy={busy} className="flex flex-col gap-4">
      <Field label={t.otpCodeLabel}>
        <TextInput
          value={code}
          onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
          onBlur={() => setCodeTouched(true)}
          autoComplete="one-time-code"
          name="one-time-code"
          required
          inputMode="numeric"
          enterKeyHint="go"
          dir="ltr"
          maxLength={6}
          minLength={4}
          placeholder="······"
          disabled={busy}
          aria-invalid={codeInvalid}
          className={`tnum text-center text-lg font-semibold ${fieldTone}`}
        />
      </Field>
      <p className="text-xs leading-[var(--leading-body)] st-mute">{t.otpSentNote}</p>
      {codeInvalid && !busy ? (
        <p role="alert" className="form-feedback -mt-2" data-kind="error">
          {t.errValidation}
        </p>
      ) : null}
      {error ? <SlideIn><ErrorBox error={error} onRetry={() => void doVerify()} /></SlideIn> : null}
      <PrimaryButton
        type="submit"
        size="lg"
        className="w-full motion-safe:active:scale-[0.99]"
        disabled={busy || code.trim().length < 4}
        aria-busy={busy}
      >
        {busy ? <BusyLabel label={t.loading} action={t.verifyAndLogin} /> : (<><span>{t.verifyAndLogin}</span> <GoArrow /></>)}
      </PrimaryButton>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        {waitSecs > 0 ? (
          <span role="status" className="text-sm st-mute">{tx(t.resendIn, { n: waitSecs })}</span>
        ) : (
          <button
            type="button"
            disabled={busy}
            onClick={() => void doRequest()}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] text-sm font-medium text-[var(--accent-ink)] outline-none transition-colors duration-[var(--dur-std)] hover:underline hover:underline-offset-4 focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:underline focus-visible:underline-offset-4 disabled:opacity-50 dark:text-[var(--accent)]"
          >
            {busy ? t.loading : t.resendCode}
          </button>
        )}
        <button
          type="button"
          disabled={busy}
          onClick={() => {
            setSent(false);
            setError(null);
          }}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] text-sm font-medium text-[var(--ink-2)] outline-none transition-colors duration-[var(--dur-std)] hover:text-[var(--ink)] hover:underline hover:underline-offset-4 focus-visible:text-[var(--ink)] focus-visible:underline focus-visible:underline-offset-4 focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 disabled:opacity-50"
        >
          {t.editNumber}
        </button>
      </div>
    </form>
  );
}

export function LoginPage() {
  const { t } = useLang();
  // Route-specific document title (WCAG 2.4.2); the public routes have no shell
  // title effect of their own.
  useEffect(() => {
    document.title = `${t.login} · ${t.appName}`;
  }, [t.login, t.appName]);
  const { login, loginWithOtp, loginWithEmailOtp, tokens, ready } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const next = safeNext(params.get('next'));
  const [userOrEmail, setUserOrEmail] = useState('');
  const [password, setPassword] = useState('');
  const [method, setMethod] = useState<'email' | 'mobile' | 'code'>('email');
  const [otpCreds, setOtpCreds] = useState<{ mobile: string; nationalCode: string; code: string } | null>(null);
  const [emailOtpCreds, setEmailOtpCreds] = useState<{ email: string; code: string } | null>(null);
  const [options, setOptions] = useState<MembershipSummary[] | null>(null);
  const [pendingOrg, setPendingOrg] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  // Inline email cues wait for interaction (blur or submit), never the first keystroke.
  const [loginTouched, setLoginTouched] = useState(false);
  const [submitAttempted, setSubmitAttempted] = useState(false);
  const [resendTouched, setResendTouched] = useState(false);
  const [resendEmail, setResendEmail] = useState('');
  const [resendDone, setResendDone] = useState(false);
  const [resendBusy, setResendBusy] = useState(false);
  const [resendError, setResendError] = useState<unknown>(null);
  const loginGateId = useId();
  const tabsId = useId();
  const emailFormRef = useRef<HTMLFormElement | null>(null);
  const resendFormRef = useRef<HTMLFormElement | null>(null);
  const optionsListRef = useRef<HTMLDivElement | null>(null);
  const [signedOut] = useState(() => {
    // One-time signed-out confirmation (set only by an explicit logout, never by expiry).
    if (sessionStorage.getItem('dl.signedOut')) {
      sessionStorage.removeItem('dl.signedOut');
      return true;
    }
    return false;
  });
  const [dirtyLogout] = useState(() => {
    if (sessionStorage.getItem('dl.logoutDirty')) {
      sessionStorage.removeItem('dl.logoutDirty');
      return true;
    }
    return false;
  });

  function goNext() {
    // A completed sign-in ends the registration pending state for this tab.
    savePendingRegistration(null);
    navigate(next ?? '/gate', { replace: true });
  }

  // After a failed email login the ErrorBox announces via role=alert; land
  // focus in the password field so retry is one keystroke away. Guarded to the
  // visible email panel (the OTP panel shares this error slot while hidden).
  useEffect(() => {
    if (!error || busy || method !== 'email' || options) return;
    emailFormRef.current?.querySelector<HTMLInputElement>('input[type="password"]')?.focus({ preventScroll: true });
  }, [error, busy, method, options]);

  // A failed confirm-email resend keeps its form visible: focus the address so
  // the retry path (the Send button below) is immediately reachable.
  useEffect(() => {
    if (!resendError || resendBusy || resendDone) return;
    resendFormRef.current?.querySelector<HTMLInputElement>('input')?.focus({ preventScroll: true });
  }, [resendError, resendBusy, resendDone]);

  // Membership choice is a new view: move focus to the first org so keyboard
  // users land on the list, not on the unmounted form behind it.
  useEffect(() => {
    if (!options || options.length === 0) return;
    optionsListRef.current?.querySelector<HTMLButtonElement>('button')?.focus({ preventScroll: true });
  }, [options]);

  // Errors appear only after a submit attempt (or after the user has typed
  // something and then emptied the field). Merely focusing through an empty
  // form — e.g. Tab on a pristine page — must never paint it red.
  const userInvalid = (submitAttempted || (loginTouched && userOrEmail.length > 0)) && !userOrEmail.trim();
  const passwordInvalid = (submitAttempted || (loginTouched && password.length > 0)) && !password;
  const showLoginGate = submitAttempted && !busy && (!userOrEmail.trim() || !password);

  async function doLogin() {
    if (busy) return;
    setLoginTouched(true);
    setSubmitAttempted(true);
    if (!userOrEmail.trim() || !password) {
      const selector = !userOrEmail.trim() ? 'input[name="username"]' : 'input[type="password"]';
      requestAnimationFrame(() =>
        emailFormRef.current?.querySelector<HTMLInputElement>(selector)?.focus({ preventScroll: true }));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const data = await login(userOrEmail.trim(), password);
      if (data.requiresSelection && data.memberships.length > 1) {
        setOptions(data.memberships);
        setBusy(false);
        return;
      }
      goNext();
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    void doLogin();
  }

  async function pickOrg(orgId: string) {
    if (busy) return;
    setBusy(true);
    setPendingOrg(orgId);
    setError(null);
    try {
      if (method === 'mobile' && otpCreds) {
        // Same in-memory credential pattern as the password flow: the code is
        // re-verified for the chosen org, then dropped (never persisted).
        await loginWithOtp(otpCreds.mobile, otpCreds.nationalCode, otpCreds.code, orgId);
        setOtpCreds(null);
      } else if (method === 'code' && emailOtpCreds) {
        await loginWithEmailOtp(emailOtpCreds.email, emailOtpCreds.code, orgId);
        setEmailOtpCreds(null);
      } else {
        await login(userOrEmail, password, orgId);
        setPassword('');
      }
      goNext();
    } catch (err) {
      setError(err);
      setBusy(false);
      // Correct password, unconfirmed email: prefill the resend form so the message
      // the user just saw has an immediate action next to it.
      if (err instanceof ApiError && err.problem?.code === 'email-not-confirmed') {
        setResendEmail((current) => current || userOrEmail);
      }
    }
  }

  async function doResend() {
    if (resendBusy) return;
    setResendTouched(true);
    if (!resendEmail.trim()) return;
    setResendBusy(true);
    setResendError(null);
    try {
      // Always-200 endpoint: no account enumeration either way.
      await api('/auth/email/request-confirm', {
        method: 'POST',
        body: JSON.stringify({ email: resendEmail.trim() }),
      });
      setResendDone(true);
    } catch (err) {
      // The server answered (even with an error status) → anti-enumeration "sent".
      // A transport failure means we never reached the server → honest error, keep
      // the form so the user can retry (UX-08: never report success while offline).
      if (err instanceof ApiError) setResendDone(true);
      else setResendError(err);
    } finally {
      setResendBusy(false);
    }
  }

  function resend(event: FormEvent) {
    event.preventDefault();
    void doResend();
  }

  return (
    <AuthFrame title={t.login} eyebrow={t.workspace}>
      {ready && tokens && !options ? <Navigate to={next && !next.startsWith('/login') ? next : '/gate'} replace /> : null}
      {signedOut ? (
        <SlideIn>
          <p role="status" className="mb-4 rounded-[var(--r-md)] border border-[var(--info)]/25 bg-[var(--info-soft)] p-3 text-sm leading-[var(--leading-body)] st-info">
            {t.signedOutNotice}
          </p>
        </SlideIn>
      ) : null}
      {dirtyLogout ? (
        <SlideIn>
          <p role="alert" className="mb-4 rounded-[var(--r-md)] border border-[var(--warn)]/25 bg-[var(--warn-soft)] p-3 text-sm leading-[var(--leading-body)] st-warn">
            {t.dirtyLogoutNotice}
          </p>
        </SlideIn>
      ) : null}
      {options ? (
        <div ref={optionsListRef} className="flex flex-col gap-2.5">
          <p className="text-sm leading-[var(--leading-body)] st-mute">{t.requiresSelectionHint}</p>
          {options.map((m) => (
            <button
              key={m.membershipId}
              type="button"
              aria-disabled={busy}
              onClick={() => void pickOrg(m.orgId)}
              className={`group flex min-h-[56px] w-full items-center justify-between gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3.5 py-2.5 text-start text-sm outline-none transition-[border-color,background-color,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] hover:border-[var(--accent)] hover:bg-[var(--surface)] focus-visible:border-[var(--accent)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--surface)] motion-safe:active:scale-[0.995]${busy ? ' opacity-50' : ''}`}
            >
              <span className="min-w-0">
                <span className="block truncate font-semibold">{m.orgName}</span>
                <span className="mt-0.5 block text-xs st-mute">{m.roles.join(', ') || '—'}</span>
              </span>
              <span
                aria-hidden
                className="shrink-0 text-[var(--ink-3)] transition-transform duration-[var(--dur-std)] ease-[var(--ease-out)] group-hover:translate-x-0.5 rtl:group-hover:-translate-x-0.5"
              >
                <GoArrow />
              </span>
            </button>
          ))}
          {error ? (
            <SlideIn>
              <ErrorBox error={error} onRetry={pendingOrg ? () => void pickOrg(pendingOrg) : undefined} />
            </SlideIn>
          ) : null}
        </div>
      ) : (
        <>
          <p className="mb-4 text-sm leading-[var(--leading-body)] st-mute">{t.loginGreeting}</p>
          <div aria-disabled={busy} className={busy ? 'pointer-events-none opacity-60' : undefined}>
            <MethodTabs
              value={method}
              onChange={(v) => { setMethod(v); setError(null); }}
              baseId={tabsId}
            />
          </div>
          {/* All panels stay mounted in one grid cell: the wrapper keeps the
              height of the tallest panel, so switching methods never makes the
              sheet jump vertically. Inactive panels are `inert` + invisible,
              leaving the tab order while preserving typed input. */}
          <div className="mt-6 grid">
          <div
            role="tabpanel"
            id={`${tabsId}-panel-email`}
            aria-label={t.signInWithEmail}
            inert={method !== 'email'}
            className={`col-start-1 row-start-1 ${method === 'email' ? '' : 'invisible'}`}
          >
            <form ref={emailFormRef} onSubmit={submit} noValidate aria-busy={busy} className="flex flex-col gap-4">
              <Field label={t.userOrEmail}>
                <TextInput
                  value={userOrEmail}
                  onChange={(e) => setUserOrEmail(e.target.value)}
                  onBlur={() => setLoginTouched(true)}
                  autoComplete="username"
                  name="username"
                  required
                  maxLength={320}
                  dir="ltr"
                  enterKeyHint="next"
                  autoCapitalize="none"
                  autoCorrect="off"
                  spellCheck={false}
                  disabled={busy}
                  aria-invalid={userInvalid}
                  aria-describedby={showLoginGate ? loginGateId : undefined}
                  className={fieldTone}
                />
              </Field>
              <PasswordField
                label={t.password}
                value={password}
                onChange={(v) => setPassword(v)}
                autoComplete="current-password"
                name="current-password"
                required
                disabled={busy}
                invalid={passwordInvalid}
                extraDescribedBy={showLoginGate ? loginGateId : undefined}
              />
              {showLoginGate ? (
                <p id={loginGateId} role="alert" className="form-feedback -mt-2" data-kind="error">
                  {t.errValidation}
                </p>
              ) : null}
              {error ? (
                <SlideIn>
                  <ErrorBox error={error} onRetry={() => void doLogin()} />
                </SlideIn>
              ) : null}
              <PrimaryButton
                type="submit"
                size="lg"
                className="w-full motion-safe:active:scale-[0.99]"
                disabled={busy}
                aria-busy={busy}
                aria-describedby={showLoginGate ? loginGateId : undefined}
              >
                {busy ? <BusyLabel label={t.loading} action={t.login} /> : (<><span>{t.login}</span> <GoArrow /></>)}
              </PrimaryButton>
            </form>
          </div>
          <div
            role="tabpanel"
            id={`${tabsId}-panel-mobile`}
            aria-label={t.signInWithMobile}
            inert={method !== 'mobile'}
            className={`col-start-1 row-start-1 ${method === 'mobile' ? '' : 'invisible'}`}
          >
            <OtpLoginForm
              busy={busy}
              setBusy={setBusy}
              error={error}
              setError={setError}
              active={method === 'mobile'}
              onSelection={(memberships, creds) => {
                setOptions(memberships);
                setOtpCreds(creds);
                setBusy(false);
              }}
              onDone={() => goNext()}
            />
          </div>
          <div
            role="tabpanel"
            id={`${tabsId}-panel-code`}
            aria-label={t.signInWithCode}
            inert={method !== 'code'}
            className={`col-start-1 row-start-1 ${method === 'code' ? '' : 'invisible'}`}
          >
            <EmailCodeForm
              busy={busy}
              setBusy={setBusy}
              error={error}
              setError={setError}
              active={method === 'code'}
              onUsePassword={() => { setMethod('email'); setError(null); }}
              onSelection={(memberships, creds) => {
                setOptions(memberships);
                setEmailOtpCreds(creds);
                setBusy(false);
              }}
              onDone={() => goNext()}
            />
          </div>
          </div>
          {/* Method-independent footer: password recovery, registration and a
              confirmation resend stay available whichever sign-in method is
              active. Keeping it outside the tab panels also removes the large
              dead area a shorter panel would leave inside a stable sheet. */}
          <div className="mt-2 flex flex-wrap items-center justify-between gap-x-4 gap-y-1 text-sm">
            <Link
              to="/forgot-password"
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] font-medium text-[var(--ink-2)] underline decoration-[var(--border-strong)] underline-offset-4 outline-none transition-colors duration-[var(--dur-std)] hover:text-[var(--accent-ink)] hover:decoration-current focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 dark:hover:text-[var(--accent)]"
            >
              {t.forgotPassword}
            </Link>
            <Link
              to="/register"
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] font-semibold text-[var(--accent-ink)] underline-offset-4 outline-none transition-colors duration-[var(--dur-std)] hover:underline focus-visible:underline focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 dark:text-[var(--accent)]"
            >
              {t.register}
            </Link>
          </div>
          <details className="group mt-2 border-t border-[var(--border)] text-sm">
            <summary className="flex min-h-[44px] cursor-pointer list-none items-center justify-between gap-2 text-[0.8125rem] font-medium text-[var(--ink-2)] outline-none transition-colors duration-[var(--dur-std)] hover:text-[var(--ink)] focus-visible:text-[var(--ink)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 [&::-webkit-details-marker]:hidden">
              {t.resendConfirm}
              <ChevronDown
                aria-hidden
                className="h-4 w-4 shrink-0 text-[var(--ink-3)] transition-transform duration-[var(--dur-std)] ease-[var(--ease-out)] group-open:rotate-180"
              />
            </summary>
            {resendDone ? (
              <p role="status" className="py-2 leading-[var(--leading-body)] st-mute">{t.confirmSent}</p>
            ) : (
              <form ref={resendFormRef} onSubmit={resend} noValidate aria-busy={resendBusy} className="flex flex-col gap-2 pb-3 pt-1 sm:flex-row sm:items-end">
                <div className="min-w-0 flex-1">
                  <Field label={t.email}>
                    <TextInput
                      type="email"
                      value={resendEmail}
                      onChange={(e) => setResendEmail(e.target.value)}
                      onBlur={() => setResendTouched(true)}
                      autoComplete="email"
                      name="email"
                      required
                      maxLength={320}
                      dir="ltr"
                      enterKeyHint="send"
                      autoCapitalize="none"
                      autoCorrect="off"
                      spellCheck={false}
                      disabled={resendBusy}
                      aria-invalid={resendTouched && !resendEmail.trim()}
                      className={fieldTone}
                    />
                  </Field>
                </div>
                <PrimaryButton type="submit" variant="secondary" disabled={resendBusy || !resendEmail.trim()} aria-busy={resendBusy}>
                  {resendBusy ? <BusyLabel label={t.loading} action={t.send} /> : t.send}
                </PrimaryButton>
              </form>
            )}
            {!resendDone && resendError ? (
              <div className="pb-2"><SlideIn><ErrorBox error={resendError} onRetry={() => void doResend()} /></SlideIn></div>
            ) : null}
          </details>
        </>
      )}
    </AuthFrame>
  );
}
