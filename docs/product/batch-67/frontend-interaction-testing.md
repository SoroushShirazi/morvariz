# Frontend Interaction Testing (`frontend/e2e-mock/`, `playwright.mock.config.ts`)

## Why mocked interaction tests (not full E2E)
Full E2E (`scripts/run-e2e.ps1`) stays blocked: foreign `:5173` occupant (calm-wolf, PID 17168,
untouched), shared-Test-DB fixtures without cleanup (Batch63/64 rationale, unchanged). The new
layer does not touch that gate: own-tree vite on `:5190`, per-test route mocks, real isolated
Test API only for auth/org bootstrap (`seedOrg` → register/confirm/create-org, synthetic
`mock-*` users). No fixture writes against any shared database, no dev-inbox reads.

## What runs (9 tests, desktop-1280, system Chrome channel)
`frontend/e2e-mock/assets.spec.ts` (5):
1. Filters narrow the list through the server contract (name substring + exact content-type;
   mock asserts the query params the page actually sends).
2. Pagination uses server totals (`1 / 3` → `2 / 3`) and detail shows metadata, uploader,
   linked case deep link (`/cases/case-9`), version predecessor.
3. Empty and error states recover through retry (500 → alert + Retry → data).
4. Preview dialog (open/Escape), single download (filename assertion), bulk-check count.
5. Grid/list toggle, fa RTL (`html[dir=rtl]`, Persian heading), real file-picker upload
   (multipart POST intercepted) → new row appears.

`frontend/e2e-mock/desk.spec.ts` (4):
1. Dashboard counts render and link to matching filtered queues.
2. Status filtering narrows the queue; owner select values resolve (Dana/Omar); unknown
   membership falls back to `Assigned`; description line shown.
3. Quick-assign success updates the row; armed-409 surfaces an alert and refreshes; second
   assign succeeds (2 assign calls observed).
4. Queue empty/error/retry cycle.

## Mock-hygiene rules learned (documented for reuse)
- Key failure mocks on request parameters (e.g. `q=x`), never on call counts: React 18
  StrictMode double-fires mount effects in dev, which silently consumes sequence-counted
  failures before the test acts.
- Register `waitForResponse` BEFORE the triggering action (`Promise.all`) — instant mocks
  otherwise win the race and the waiter times out after the UI already updated.
- `getByText` also matches `<option>` text: assert select state via `toHaveValue`, and scope
  visible-text assertions to links/rows that options cannot leak into.
- Default product locale is fa: force `dl.lang=en` via `addInitScript` for English assertions.
