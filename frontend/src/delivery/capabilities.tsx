// Delivery capability: fetched once at boot (main.tsx) and cached for the app
// session. Pages ask this instead of offering an action that can only fail.
// Anonymous endpoint: it works on the sign-in screen too and exposes no config.

import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import { SecondaryButton, Skeleton } from '../components/ui';
import { useLang } from '../i18n/lang';

export type DeliveryCapabilityReason = 'not-configured' | 'provider-error';

export interface DeliveryCapabilities {
  email: { available: boolean; reason?: DeliveryCapabilityReason | null };
  sms: { available: boolean; reason?: DeliveryCapabilityReason | null };
}

interface DeliveryCapabilityState {
  capabilities: DeliveryCapabilities | null;
  /** True while the first read is in flight (no answer yet). */
  loading: boolean;
  /** True when the read failed; callers must not assume email works. */
  failed: boolean;
  /** null = not known yet (loading/failed); never treat null as available. */
  emailAvailable: boolean | null;
  smsAvailable: boolean | null;
  refresh: () => void;
}

let cached: DeliveryCapabilities | null = null;
let flight: Promise<DeliveryCapabilities | null> | null = null;

/** Boot prefetch. Failures are not cached, so a page mount retries once. */
export function prefetchDeliveryCapabilities(): Promise<DeliveryCapabilities | null> {
  if (cached) return Promise.resolve(cached);
  flight ??= api<DeliveryCapabilities>('/delivery/capabilities')
    .then((value) => {
      cached = value;
      return value;
    })
    .catch(() => null)
    .finally(() => {
      flight = null;
    });
  return flight;
}

export function useDeliveryCapabilities(): DeliveryCapabilityState {
  const [capabilities, setCapabilities] = useState<DeliveryCapabilities | null>(cached);
  const [loading, setLoading] = useState(capabilities === null);
  const [failed, setFailed] = useState(false);
  const [nonce, setNonce] = useState(0);

  useEffect(() => {
    if (capabilities) return;
    let live = true;
    setLoading(true);
    setFailed(false);
    void prefetchDeliveryCapabilities().then((value) => {
      if (!live) return;
      setCapabilities(value);
      setLoading(false);
      setFailed(value === null);
    });
    return () => {
      live = false;
    };
  }, [capabilities, nonce]);

  const refresh = useCallback(() => {
    cached = null;
    flight = null;
    setCapabilities(null);
    setFailed(false);
    setNonce((n) => n + 1);
  }, []);

  return {
    capabilities,
    loading,
    failed,
    emailAvailable: capabilities?.email.available ?? null,
    smsAvailable: capabilities?.sms?.available ?? null,
    refresh,
  };
}

/** Honest replacement for an invite form that cannot work. Deliberately has no
 * "retry" for a known-unavailable provider (that retry could only fail again);
 * the retry action exists only for a failed capability *check*. */
export function EmailDeliveryNotice({
  loading,
  failed,
  reason,
  onRetry,
}: {
  loading: boolean;
  failed: boolean;
  reason?: DeliveryCapabilityReason | null;
  onRetry?: () => void;
}) {
  const { t } = useLang();

  if (loading) return <Skeleton lines={2} />;

  if (failed) {
    return (
      <div role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
        <p className="text-sm font-semibold">{t.emailDeliveryCheckFailed}</p>
        {onRetry ? (
          <div className="mt-2">
            <SecondaryButton type="button" onClick={onRetry}>{t.emailDeliveryCheckRetry}</SecondaryButton>
          </div>
        ) : null}
      </div>
    );
  }

  return (
    <div role="status" className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3">
      <p className="text-sm font-semibold">{t.emailDeliveryUnavailable}</p>
      <p className="mt-1 text-xs leading-6 st-mute">{t.emailDeliveryUnavailableBody}</p>
      <p className="mt-1 text-xs leading-6 st-faint">
        {reason === 'provider-error'
          ? t.emailDeliveryReasonProviderError
          : t.emailDeliveryReasonNotConfigured}
      </p>
    </div>
  );
}
