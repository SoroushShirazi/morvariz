// LicenseBanner: the app's only license surface. Mounted in-flow inside the
// authenticated shell (never a fixed overlay, never a dismissible toast).
//
// State comes from the server verdict, not a local re-derivation of expiry:
//   code = license-not-required → nothing (this org never had a license row)
//   code = license-expiring-soon → quiet strip with a minute-resolution
//                                  countdown (role=status, aria-live=polite:
//                                  announced politely, never interrupting)
//   mode = ReadOnly | Blocked    → persistent strip: changes are disabled, the
//                                  plain reason mapped from `code`, seats (when
//                                  the server reports a limit), and the fact
//                                  that export still works
//   anything else (Active)       → nothing at all — no permanent banner noise
//
// Loading reserves no space (no placeholder CLS). A failed fetch shows exactly
// one neutral line with retry, after the failure. 403 => hidden.
//
// The server remains the authority on writes; this strip only explains state.
// No animation, no letter-spacing on fa/ar (no tracking classes), logical
// properties only.

import { AlertTriangle, Info, RefreshCw } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { ApiError } from '../api/client';
import { useApi } from './useApi';
import { tx, useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import { useDisplayPrefs } from '../theme/display';
import type { Dict, Lang } from '../i18n/strings';

/** One visible update per minute at most; the text only changes on minute borders. */
const TICK_MS = 60_000;

/** GET /api/v1/license/status — exact server payload (org-scoped, authenticated). */
interface LicenseStatus {
  licensed?: boolean | null;
  licenseId?: string | null;
  orgId?: string | null;
  planCode?: string | null;
  expiresAtUtc?: string | null;
  remainingSeconds?: number | null;
  mode?: string | null;
  code?: string | null;
  seatLimit?: number | null;
  seatsUsed?: number | null;
  source?: string | null;
  deviceId?: string | null;
}

/**
 * Stable server codes → dictionary keys. Unknown codes (including the healthy
 * ones, which never reach this map) stay generic — a raw code is never shown.
 */
const REASON_KEY: Record<string, keyof Dict> = {
  'license-read-only': 'licReasonExpired',
  'license-revoked': 'licReasonRevoked',
  'license-device-mismatch': 'licReasonDevice',
  'license-clock-tampered': 'licReasonClock',
};

/**
 * Remaining whole seconds. The server's `remainingSeconds` is authoritative
 * (client clock skew must never extend a license), decayed locally since the
 * response landed; `expiresAtUtc` is only a fallback when the count is absent.
 */
function secondsLeft(
  status: LicenseStatus,
  nowMs: number,
  responseAtMs: number,
): number | null {
  if (typeof status.remainingSeconds === 'number' && Number.isFinite(status.remainingSeconds)) {
    const elapsed = Math.max(0, Math.floor((nowMs - responseAtMs) / 1000));
    return Math.max(0, Math.floor(status.remainingSeconds) - elapsed);
  }
  if (status.expiresAtUtc) {
    const at = Date.parse(status.expiresAtUtc);
    if (!Number.isNaN(at)) return Math.max(0, Math.floor((at - nowMs) / 1000));
  }
  return null;
}

/** Human duration in the current locale; digits are localized with formatCount. */
function durationText(seconds: number, t: Dict, lang: Lang): string {
  const minutes = Math.floor(seconds / 60);
  if (minutes < 1) return t.licTimeUnderMinute;
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours < 1) return tx(t.licTimeMinutes, { minutes: formatCount(minutes, lang) });
  if (rest === 0) return tx(t.licTimeHours, { hours: formatCount(hours, lang) });
  return tx(t.licTimeHoursMinutes, {
    hours: formatCount(hours, lang),
    minutes: formatCount(rest, lang),
  });
}

function Strip({
  children,
  tone,
  live = false,
}: {
  children: React.ReactNode;
  tone: 'warn' | 'err' | 'neutral';
  /** Announce politely (never assertively) — this strip never interrupts. */
  live?: boolean;
}) {
  const skin =
    tone === 'warn'
      ? 'border-[var(--warn)]/40 bg-[var(--warn-soft)]'
      : tone === 'err'
        ? 'border-[var(--err)]/40 bg-[var(--err-soft)]'
        : 'border-[var(--border)] bg-[var(--surface-tint)]';
  return (
    <div className={`border-b ${skin}`} {...(live ? { role: 'status', 'aria-live': 'polite' as const } : {})}>
      {children}
    </div>
  );
}

export function LicenseBanner() {
  const { t, lang } = useLang();
  // Subscription only: formatDateTime reads the stored display timezone, so a
  // timezone change must re-render this strip (same rule as other dated views).
  useDisplayPrefs();
  const { data, error, refresh } = useApi<LicenseStatus>('/license/status');

  const [nowMs, setNowMs] = useState(() => Date.now());
  // Response arrival time for the local decay of remainingSeconds. Recomputed
  // only when the payload changes, so refreshes re-baseline exactly once.
  const receivedAtMs = useMemo(() => Date.now(), [data]);

  // The server decides the state; the client only picks presentation.
  const restricted = data?.mode === 'ReadOnly' || data?.mode === 'Blocked';
  const expiringSoon = data?.code === 'license-expiring-soon';
  const active = restricted || expiringSoon;

  useEffect(() => {
    // Nothing to count down outside the expiring state. A single interval per
    // banner; the rendered string changes at most once per minute.
    if (!expiringSoon) return;
    const id = window.setInterval(() => setNowMs(Date.now()), TICK_MS);
    return () => window.clearInterval(id);
  }, [expiringSoon]);

  useEffect(() => {
    // Long-lived tabs: re-read the state when the user comes back instead of
    // trusting a strip that may be hours old.
    const onVisible = () => {
      if (document.visibilityState === 'visible') refresh();
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => document.removeEventListener('visibilitychange', onVisible);
  }, [refresh]);

  // Permission failure: the principal may not read license state — stay hidden.
  const denied = error instanceof ApiError && error.problem.status === 403;
  if (denied) return null;

  if (!data) {
    // Loading: render nothing (no reserved gap). A failed fetch is the only
    // case that gets a line — and it appears after the failure, not before.
    if (!error) return null;
    return (
      <div data-license-state="unavailable">
        <Strip tone="neutral" live>
          <div className="mx-auto flex w-full max-w-6xl items-center gap-2 px-3 text-start text-xs leading-6 md:px-6 lg:px-8">
            <Info aria-hidden className="size-4 shrink-0 st-faint" />
            <p className="min-w-0 flex-1 st-mute">{t.licStatusUnavailable}</p>
            <button
              type="button"
              onClick={refresh}
              className="inline-flex min-h-[44px] shrink-0 items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold underline decoration-[var(--border)] underline-offset-2 hover:decoration-current focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
            >
              <RefreshCw aria-hidden className="size-3.5" />
              {t.retry}
            </button>
          </div>
        </Strip>
      </div>
    );
  }

  // No license row for this organization: silence, exactly like a healthy one.
  if (data.code === 'license-not-required') return null;
  // Explicitly unlicensed with nothing restricted to explain: silence too.
  if (data.licensed === false && !active) return null;

  // Anything the server did not mark as expiring/restricted is healthy: no DOM.
  if (!active) return null;

  // Seats are shown only from real server numbers; never defaulted or guessed.
  const seatLine =
    typeof data.seatLimit === 'number' &&
    data.seatLimit > 0 &&
    typeof data.seatsUsed === 'number'
      ? tx(t.licSeatsUsed, {
          used: formatCount(data.seatsUsed, lang),
          limit: formatCount(data.seatLimit, lang),
        })
      : null;

  // `expiresAtUtc` is nullable for unlicensed responses — never format a null.
  const expiresIso = data.expiresAtUtc ?? null;
  const expiresLabel =
    expiresIso && !Number.isNaN(Date.parse(expiresIso)) ? formatDateTime(expiresIso, lang) : null;

  if (restricted) {
    const blocked = data.mode === 'Blocked';
    const reasonKey = (data.code && REASON_KEY[data.code]) || 'licReasonUnknown';
    const tone = blocked ? 'err' : 'warn';
    return (
      <div data-license-state={blocked ? 'blocked' : 'readonly'}>
        <Strip tone={tone} live>
          <div className="mx-auto flex w-full max-w-6xl items-start gap-2 px-3 py-2.5 text-start md:px-6 lg:px-8">
            <AlertTriangle
              aria-hidden
              className={`mt-1 size-4 shrink-0 ${blocked ? 'text-[var(--err)]' : 'text-[var(--warn)]'}`}
            />
            <div className="min-w-0">
              <p
                className={`text-xs font-bold leading-6 ${
                  blocked ? 'text-[var(--err)]' : 'text-[var(--warn)]'
                }`}
              >
                {blocked ? t.licBlockedTitle : t.licReadOnlyTitle}
              </p>
              <p className="text-xs leading-6 st-mute">
                {blocked ? t.licBlockedBody : t.licReadOnlyBody}
              </p>
              <p className="text-xs leading-6 st-mute">{t[reasonKey]}</p>
              <p className="text-xs leading-6 st-mute">{t.licExportNote}</p>
              {seatLine || expiresLabel ? (
                <p className="text-[0.6875rem] leading-6 st-faint">
                  {seatLine}
                  {seatLine && expiresLabel ? ' · ' : null}
                  {expiresLabel ? tx(t.licExpiresAt, { date: expiresLabel }) : null}
                </p>
              ) : null}
            </div>
          </div>
        </Strip>
      </div>
    );
  }

  // Expiring soon: server already decided; the count only supplies the text.
  // If neither count nor expiry is present, the title still tells the truth —
  // never invent a deadline.
  const remaining = secondsLeft(data, nowMs, receivedAtMs);
  return (
    <div data-license-state="expiring">
      <Strip tone="warn" live>
        <div className="mx-auto flex w-full max-w-6xl items-start gap-2 px-3 py-2 text-start text-xs leading-6 md:px-6 lg:px-8">
          <Info aria-hidden className="mt-1 size-4 shrink-0 text-[var(--warn)]" />
          <p className="min-w-0">
            <span className="font-semibold text-[var(--warn)]">{t.licExpiringTitle}</span>
            {remaining !== null ? (
              <>
                {' — '}
                <span className="st-mute">
                  {tx(t.licExpiringBody, { time: durationText(remaining, t, lang) })}
                </span>
              </>
            ) : null}
            {seatLine ? <span className="st-faint"> · {seatLine}</span> : null}
          </p>
        </div>
      </Strip>
    </div>
  );
}
