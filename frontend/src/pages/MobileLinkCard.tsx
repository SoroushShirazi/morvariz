// M36: account-level mobile + national-code linking (OTP purpose=link).
// Rendered on the Account page. The verified binding is what later allows
// anonymous OTP login; nothing here mints a session. When this installation has
// no SMS provider the card explains that instead of offering a form that can
// only answer 503.

import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../api/client';
import { tx, useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import { Button, ErrorBox, Field, FwdArrow, SecondaryButton, Section, TextInput } from '../components/ui';
import { useDeliveryCapabilities } from '../delivery/capabilities';

export function MobileLinkCard() {
  const { t, lang } = useLang();
  const { loading: capsLoading, failed: capsFailed, smsAvailable, refresh: refreshCaps } = useDeliveryCapabilities();
  const [mobile, setMobile] = useState('');
  const [nationalCode, setNationalCode] = useState('');
  const [code, setCode] = useState('');
  const [sent, setSent] = useState(false);
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [cooldownUntil, setCooldownUntil] = useState(0);
  const [now, setNow] = useState(() => Date.now());
  // Step focus contract: each step (number → code → done, and back to number
  // via "edit") unmounts the focused control, so focus is seated deliberately
  // instead of dropping to <body>. (TextInput is shared, so inputs are
  // targeted by id; the native done message keeps a ref.)
  const doneRef = useRef<HTMLParagraphElement>(null);
  const prevStep = useRef<'form' | 'code' | 'done'>('form');
  useEffect(() => {
    const step = done ? 'done' : sent ? 'code' : 'form';
    if (step !== prevStep.current) {
      prevStep.current = step;
      if (step === 'done') doneRef.current?.focus();
      else document.getElementById(step === 'code' ? 'link-code' : 'link-mobile')?.focus();
    }
  }, [sent, done]);

  useEffect(() => {
    if (!sent || cooldownUntil <= Date.now()) return;
    const id = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(id);
  }, [sent, cooldownUntil]);
  const waitSecs = Math.max(0, Math.ceil((cooldownUntil - now) / 1000));
  // One-shot "resend is available again" announcement: the ticking countdown
  // itself is deliberately NOT live (it would re-announce every second).
  const [readyAnnounced, setReadyAnnounced] = useState(false);
  useEffect(() => {
    if (waitSecs > 0 && readyAnnounced) setReadyAnnounced(false);
    else if (waitSecs === 0 && sent && !done && !readyAnnounced) setReadyAnnounced(true);
  }, [waitSecs, sent, done, readyAnnounced]);

  async function sendLinkCode(): Promise<void> {
    await api('/auth/otp/request', {
      method: 'POST',
      body: JSON.stringify({ mobile, nationalCode, purpose: 'link' }),
    });
  }

  async function request(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await sendLinkCode();
      setSent(true);
      setCode('');
      // UX hint only — the server enforces the real 60s cooldown (409 on early resend).
      setCooldownUntil(Date.now() + 60_000);
      setNow(Date.now());
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function resend() {
    if (busy || waitSecs > 0) return;
    setBusy(true);
    setError(null);
    try {
      await sendLinkCode();
      setCooldownUntil(Date.now() + 60_000);
      setNow(Date.now());
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function link(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await api('/auth/otp/link', {
        method: 'POST',
        body: JSON.stringify({ mobile, nationalCode, code }),
      });
      setDone(true);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  // Without an SMS provider the number can never be verified, so the form is
  // replaced by the honest state instead of a submit that always answers 503.
  if (!capsLoading && (capsFailed || smsAvailable === false)) {
    return (
      <Section title={t.linkMobileTitle}>
        <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
          <p className="font-semibold">{t.linkMobileUnavailable}</p>
          <p className="mt-1 text-xs leading-6 st-mute">{t.linkMobileUnavailableHint}</p>
          {capsFailed ? (
            <div className="mt-2">
              <SecondaryButton type="button" onClick={refreshCaps}>{t.emailDeliveryCheckRetry}</SecondaryButton>
            </div>
          ) : null}
        </div>
      </Section>
    );
  }

  return (
    <Section title={t.linkMobileTitle} hint={t.linkMobileHint}>
      {busy ? <span role="status" className="sr-only">{t.loading}</span> : null}
      {readyAnnounced && waitSecs === 0 && sent && !done ? (
        <span role="status" className="sr-only">{t.resendCode}</span>
      ) : null}
      {done ? (
        <p ref={doneRef} tabIndex={-1} role="status" className="rounded-[var(--r-md)] bg-[var(--ok-soft)] p-3 text-sm st-ok focus:outline-none">
          {t.linkMobileDone}
        </p>
      ) : !sent ? (
        <form onSubmit={request} aria-busy={busy} className="grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
          <Field label={t.mobileNumber}>
            <TextInput
              id="link-mobile"
              value={mobile}
              onChange={(e) => setMobile(e.target.value)}
              autoComplete="tel"
              inputMode="tel"
              dir="ltr"
              placeholder="0912…"
            />
          </Field>
          <Field label={t.nationalCode}>
            <TextInput
              value={nationalCode}
              onChange={(e) => setNationalCode(e.target.value)}
              autoComplete="off"
              inputMode="numeric"
              dir="ltr"
              maxLength={10}
            />
          </Field>
          <div>
            <Button type="submit" disabled={busy}>
              {t.sendCode} <FwdArrow />
            </Button>
          </div>
          {error ? (
            <div className="sm:col-span-3"><ErrorBox error={error} /></div>
          ) : null}
        </form>
      ) : (
        <form onSubmit={link} aria-busy={busy} className="grid gap-3 sm:grid-cols-[1fr_auto_auto] sm:items-end">
          <Field label={t.otpCodeLabel}>
            <TextInput
              id="link-code"
              value={code}
              onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
              autoComplete="one-time-code"
              inputMode="numeric"
              dir="ltr"
              maxLength={6}
              placeholder="······"
            />
          </Field>
          <div className="flex flex-wrap items-center gap-2">
            <Button type="submit" disabled={busy || code.length < 4}>
              {t.linkMobileCta}
            </Button>
            {waitSecs > 0 ? (
              <span className="text-sm st-mute">{tx(t.resendIn, { n: formatCount(waitSecs, lang) })}</span>
            ) : (
              <SecondaryButton type="button" disabled={busy} onClick={() => void resend()}>
                {t.resendCode}
              </SecondaryButton>
            )}
            <SecondaryButton
              type="button"
              disabled={busy}
              onClick={() => {
                setSent(false);
                setError(null);
              }}
            >
              {t.editNumber}
            </SecondaryButton>
          </div>
          {error ? (
            <div className="sm:col-span-3"><ErrorBox error={error} /></div>
          ) : null}
        </form>
      )}
    </Section>
  );
}
