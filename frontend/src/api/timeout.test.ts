// Phase 12: client-side request timeout. The stubbed fetch below hangs until
// the AbortSignal fires (mirroring a dead upstream); the api client must
// reject with the stable `timeout` problem code inside the caller's budget,
// and a fast upstream must stay untouched.
import { afterEach, describe, expect, it, vi } from 'vitest';
import { api, ApiError, isAbortError } from './client';

function hangingFetch(): typeof fetch {
  return ((_url: unknown, init?: { signal?: AbortSignal }) =>
    new Promise((_resolve, reject) => {
      init?.signal?.addEventListener('abort', () => {
        reject(new DOMException('This operation was aborted', 'AbortError'));
      });
    })) as unknown as typeof fetch;
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.useRealTimers();
});

describe('api request timeout', () => {
  it('rejects with the timeout problem code inside the budget', async () => {
    vi.stubGlobal('fetch', hangingFetch());
    const started = Date.now();
    const failure = await api('/me/overview', { timeoutMs: 60 }).then(
      () => null,
      (error: unknown) => error,
    );
    const elapsed = Date.now() - started;
    expect(failure).toBeInstanceOf(ApiError);
    expect((failure as ApiError).problem.code).toBe('timeout');
    expect((failure as ApiError).problem.status).toBe(408);
    expect(elapsed).toBeLessThan(5000);
  });

  it('leaves fast responses untouched', async () => {
    vi.stubGlobal(
      'fetch',
      (async () =>
        new Response(JSON.stringify({ ok: true }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })) as unknown as typeof fetch,
    );
    const body = await api<{ ok: boolean }>('/me/overview', { timeoutMs: 60 });
    expect(body).toEqual({ ok: true });
  });

  it('lets the caller cancel a request without reporting a timeout', async () => {
    vi.stubGlobal('fetch', hangingFetch());
    const caller = new AbortController();
    const pending = api('/me/overview', { timeoutMs: 60_000, signal: caller.signal }).then(
      () => null,
      (error: unknown) => error,
    );
    // Abort only after the request is in flight (fetch has subscribed).
    await Promise.resolve();
    caller.abort();
    const failure = await pending;
    expect(isAbortError(failure)).toBe(true);
    expect(failure).not.toBeInstanceOf(ApiError);
  });

  it('forwards an already-aborted caller signal instead of starting a request', async () => {
    let sawAbortedSignal = false;
    vi.stubGlobal('fetch', ((_url: unknown, init?: { signal?: AbortSignal }) => {
      sawAbortedSignal = init?.signal?.aborted === true;
      return Promise.reject(new DOMException('This operation was aborted', 'AbortError'));
    }) as unknown as typeof fetch);
    const caller = new AbortController();
    caller.abort();
    const failure = await api('/me/overview', { signal: caller.signal }).then(
      () => null,
      (error: unknown) => error,
    );
    expect(sawAbortedSignal).toBe(true);
    expect(isAbortError(failure)).toBe(true);
  });
});
