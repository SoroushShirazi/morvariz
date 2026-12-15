// useApi: GET with loading/error/data + manual refresh. Mutations call api() directly
// and then refresh() — a successful write always refreshes the displayed data (§7.2).

import { useCallback, useEffect, useState } from 'react';
import { api, isAbortError } from '../api/client';

interface UseApi<T> {
  data: T | null;
  error: unknown;
  loading: boolean;
  refresh: () => void;
}

export function useApi<T>(path: string | null): UseApi<T> {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(path !== null);
  const [nonce, setNonce] = useState(0);

  const refresh = useCallback(() => setNonce((n) => n + 1), []);

  useEffect(() => {
    if (!path) return;
    // The request is owned by this effect: a path change, a refresh, or an
    // unmount aborts it instead of leaving a late response to race the next
    // read. `cancelled` still guards already-resolved promises so a response
    // that slipped in before the abort can never overwrite newer state.
    const controller = new AbortController();
    let cancelled = false;
    setLoading(true);
    setError(null);
    api<T>(path, { signal: controller.signal })
      .then((value) => {
        if (!cancelled) setData(value);
      })
      .catch((err: unknown) => {
        if (!cancelled && !isAbortError(err)) setError(err);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [path, nonce]);

  return { data, error, loading, refresh };
}
