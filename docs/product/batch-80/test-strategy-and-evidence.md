# Batch80 — Test Strategy & Evidence

## What ran (exact)

- `npx vitest run src/studio` → 18/18 (geometry + alignment math).
- `dotnet test DentalLab.IntegrationTests` (full) → 426/426 incl. new
  `StudioEndpointsTests` 3/3 (anon 401; cross-org blind 404 GET+POST;
  foreign-asset 404 + degenerate 422 + suspended 403/200).
- Mocked (`playwright.mock.config.ts`, Test API :5199 + vite :5190):
  full suite green incl. new `e2e-mock/batch80.spec.ts` 5/5 (unknown
  asset error, compareId split, review notes + reply, assets→studio
  link, local-only notice) and `e2e-mock/batch79.spec.ts` 3/3.
- Real (`playwright.config.ts`, isolated stack :5299/:5290, E2E DB):
  `e2e/studio.spec.ts` 18/18 + workflow test (assets→studio→back→
  files→compare→review→reopen), `e2e/design.spec.ts` 4/4.
- `npx tsc --noEmit` clean; `vite build` success.

## What was inspected but not executed

- Full 47-spec real-E2E gate (out of scope; production-adjacent specs
  above provide the regression signal).
- Physical devices (all mobile evidence is emulated viewports).
- Large-model profiling beyond the 20k-triangle synthetic case.

## Test-side-only changes (no product behavior change)

- studio.spec.ts: scoped Triangles/Extent assertions to Model info
  panel; `back`→`Back` (exact match is case-sensitive); queue-Failed
  + truncated-GLB assertions moved from global alert to per-file
  queue state (the honest Batch79 contract); canvas scrolled into
  view before coordinate clicks; plain-`label` for single-pair saves
  is product behavior (suffix only when pairs > 1).

## Category discipline

Unit ≠ component ≠ mocked-browser ≠ real-browser. The feature matrix
marks each capability with the exact evidence level; nothing is
claimed from a lower category than executed.
