// useApi: GET with loading/error/data + manual refresh. Mutations call api() directly
// and then refresh() — a successful write always refreshes the displayed data (§7.2).

import { useCallback, useEffect, useRef, useState } from 'react';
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
  const lastPath = useRef<string | null>(null);

  const refresh = useCallback(() => setNonce((n) => n + 1), []);

  useEffect(() => {
    if (!path) {
      // No authorized/requested path: drop the previous entity's state instead of
      // leaving its data on screen (a restricted document would otherwise keep
      // showing the last document's counts while `error` stays null).
      lastPath.current = null;
      setData(null);
      setError(null);
      setLoading(false);
      return;
    }
    // A new resource must never show the previous record while its own request
    // is in flight (or after it fails). A refresh of the same path keeps the
    // current data visible until the new response settles.
    if (lastPath.current !== path) {
      lastPath.current = path;
      setData(null);
      setError(null);
    }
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
        // Empty 200 / 204 bodies arrive as `undefined`; normalise to null so the
        // declared `T | null` contract holds and callers never see undefined data.
        if (!cancelled) setData(value === undefined ? null : value);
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
