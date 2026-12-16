# 09 — P1-9: stale service-worker assertion in `pwa.spec.ts`

## Defect

`frontend/e2e/pwa.spec.ts:75` asserted that the service worker contains the
literal `dentallab-os-v`. The worker was renamed to the product brand
(`frontend/public/sw.js:17` → `morvariz-v4`), so the assertion could only pass
by re-introducing the old name into product code.

## Fix

The spec now asserts the **contract**, not a release number:

```ts
const version = /const CACHE_VERSION = '([^']+)'/.exec(body)?.[1] ?? '';
expect(version).toMatch(/^morvariz-v\d+$/);
expect(body).toContain('${CACHE_VERSION}-static');
expect(body).toContain('${CACHE_VERSION}-shell');
```

This still fails if the brand regresses, if the version stops being numeric, or
if the two caches stop deriving from the version constant — without pinning the
current number, which changes every release.

`grep -r 'dentallab-os-v' frontend` now returns no product or test hits.

## Verification

`pwa.spec.ts` requires the production build served by `vite preview` on
`127.0.0.1:4173`; without it every test skips honestly. The run result is
recorded in report `14` (build + preview + `npx playwright test e2e/pwa.spec.ts`).

## Status

**FIXED** (assertion). Final runtime result: `pwa.spec.ts` 4/4 passed
against the real `vite preview :4173` final build, including the offline shell
reload test (Report 13, batch C).
