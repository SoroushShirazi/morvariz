// useApi: GET with loading/error/data + manual refresh. Mutations call api() directly
// and then refresh() — a successful write always refreshes the displayed data (§7.2).

import { useCallback, useEffect, useState } from 'react';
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

  const refresh = useCallback(() => setNonce((n) => n + 1), []);

  useEffect(() => {
    if (!path) return;
    let cancelled = false;
    setLoading(true);
    setError(null);
    api<T>(path)
      .then((value) => {
        if (!cancelled) setData(value);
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
