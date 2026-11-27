// useApi: GET with loading/error/data + manual refresh. Mutations call api() directly
// and then refresh() — a successful write always refreshes the displayed data (§7.2).

import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../api/client';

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
    let cancelled = false;
    // A new path is a new entity: drop the previous result immediately so a
    // failed lookup can never leave another record's data (and its actions) on
    // screen under the new id. `refresh()` keeps the current data while the
    // same path re-reads.
    if (lastPath.current !== path) {
      lastPath.current = path;
      setData(null);
    }
    setLoading(true);
    setError(null);
    api<T>(path)
      .then((value) => {
        // Empty 200 / 204 bodies arrive as `undefined`; normalise to null so the
        // declared `T | null` contract holds and callers never see undefined data.
        if (!cancelled) setData(value === undefined ? null : value);
      })
      .catch((err: unknown) => {
        if (!cancelled) setError(err);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [path, nonce]);

  return { data, error, loading, refresh };
}
