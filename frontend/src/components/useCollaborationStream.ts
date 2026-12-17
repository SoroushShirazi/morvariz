// Module 02: authenticated SSE client for case collaboration.
// Reuses the existing fetch-based stream pattern (access token lives only in
// runtime memory). Hints are opaque signals; the UI always refetches authorized
// REST projections. Reconnect uses bounded exponential backoff.

import { useEffect, useRef, useState } from 'react';
import { apiUrl, getAccessToken } from '../api/client';

export type CollaborationStreamState = 'connecting' | 'live' | 'offline';

export function useCollaborationStream(
  path: string | null,
  onSignal: () => void,
  retryKey = 0,
): CollaborationStreamState {
  const [state, setState] = useState<CollaborationStreamState>('connecting');
  const signalRef = useRef(onSignal);
  signalRef.current = onSignal;

  useEffect(() => {
    if (!path) {
      setState('offline');
      return;
    }
    let stopped = false;
    let controller = new AbortController();
    let retry = 0;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;

    async function connect(): Promise<void> {
      if (stopped) return;
      controller = new AbortController();
      setState((prev) => (prev === 'live' ? 'live' : 'connecting'));
      try {
        const token = getAccessToken();
        const response = await fetch(apiUrl(path!), {
          method: 'GET',
          headers: {
            Accept: 'text/event-stream',
            ...(token ? { Authorization: `Bearer ${token}` } : {}),
          },
          credentials: 'include',
          signal: controller.signal,
        });
        if (!response.ok || !response.body) throw new Error(`stream-${response.status}`);
        setState('live');
        retry = 0;
        const reader = response.body.getReader();
        const decoder = new TextDecoder();
        let buffer = '';
        for (;;) {
          const { done, value } = await reader.read();
          if (done) break;
          buffer += decoder.decode(value, { stream: true });
          let boundary = buffer.indexOf('\n\n');
          while (boundary >= 0) {
            const frame = buffer.slice(0, boundary);
            buffer = buffer.slice(boundary + 2);
            const event = frame
              .split('\n')
              .find((line) => line.startsWith('event: '))
              ?.slice('event: '.length)
              .trim();
            if (event === 'access-revoked') {
              setState('offline');
              stopped = true;
              controller.abort();
              return;
            }
            if (event === 'collaboration') signalRef.current();
            boundary = buffer.indexOf('\n\n');
          }
        }
        if (!stopped) throw new Error('stream-closed');
      } catch {
        if (stopped) return;
        setState('offline');
        const delay = Math.min(30_000, 1_000 * 2 ** Math.min(retry, 5));
        retry += 1;
        retryTimer = setTimeout(() => void connect(), delay);
      }
    }

    void connect();
    return () => {
      stopped = true;
      controller.abort();
      if (retryTimer) clearTimeout(retryTimer);
    };
  }, [path, retryKey]);

  return state;
}
