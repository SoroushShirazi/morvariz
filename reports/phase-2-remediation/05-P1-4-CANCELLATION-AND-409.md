# 05 — P1-4: request cancellation and conflict UX

## Defect 1 — caller `AbortSignal` was silently discarded

`frontend/src/api/client.ts` created its own `AbortController` for the 30s
timeout and passed only that signal to `fetch`:

```ts
// before (client.ts:225-227)
const controller = new AbortController();
const timer = setTimeout(() => controller.abort(), timeoutMs);
return await fetch(url, { ...fetchInit, signal: controller.signal });
```

`init.signal` was accepted by the public type and then overwritten. A caller
could not cancel an in-flight read, and a timeout was the only abort the client
could distinguish.

`frontend/src/components/useApi.ts` had no cleanup at all: on unmount, path
change, or refresh, the old promise kept running and could resolve into state
after newer data had already arrived.

### Fix

`client.ts` now composes both abort sources in one helper:

* a caller abort is forwarded with the caller's reason and surfaces unchanged
  as `AbortError` (`isAbortError` is exported for hooks);
* only the client's own timeout is mapped to the stable `timeout` problem
  (`ApiError`, status 408), so the localized `errTimeout` message still resolves;
* the timer and the abort listener are disposed in `finally`.

`apiUpload` and `apiDownload` use the same helper with no caller signal.

`useApi` now owns an `AbortController` per effect run and aborts it on cleanup;
`isAbortError` failures are treated as cancellation, never as a user-visible
error, and a `cancelled` flag still guards promises that resolved before the
abort.

### Evidence

```text
frontend/src/api/timeout.test.ts
  ✓ times out with the stable timeout problem
  ✓ leaves fast responses untouched
  ✓ lets the caller cancel a request without reporting a timeout
  ✓ forwards an already-aborted caller signal instead of starting a request
  Test Files  1 passed (1)
  Tests       4 passed (4)
```

The two last tests are new and pin the distinction: a caller abort must not
become an `ApiError`, and a pre-aborted caller signal must reach `fetch` already
aborted (no request is started).

`npx tsc --noEmit` → exit 0. `node scripts/check-i18n.mjs` → 0 problems.

## Defect 2 — "generic 409 UX"

This half of the finding did **not** reproduce. The client already resolves a
conflict through the stable problem code, and the copy is specific and
actionable:

* `frontend/src/i18n/errors.ts:15` maps `conflict` → `errConflict`;
  `:30` maps HTTP 409 → the same key for problem payloads without a code.
* `errConflict` exists in all four dictionaries (fa `:1053`, en `:6011`,
  ar `:10970`, de `:15926`), e.g. en: *"This action conflicts with the current
  state. Refresh and try again."*
* `frontend/src/i18n/errors.test.ts:17` pins the mapping.

No code change was made for this half; changing copy without a reproduction
would have been invented work. Status: **VERIFIED — no defect found**.

## Status

* Caller cancellation + cleanup: **FIXED**, 4/4 tests, typecheck green.
* 409 UX: **VERIFIED CORRECT** (existing behavior, 4 locales).
